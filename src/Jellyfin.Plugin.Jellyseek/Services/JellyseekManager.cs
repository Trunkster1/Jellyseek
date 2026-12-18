using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Jellyseek.Configuration;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Jellyseek.Services;

/// <summary>An error to show the user as-is.</summary>
public class JellyseekException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="JellyseekException"/> class.</summary>
    /// <param name="message">Message.</param>
    public JellyseekException(string message)
        : base(message)
    {
    }
}

/// <summary>Searches, queues whole albums in slskd, watches the transfers and files finished albums into the library.</summary>
public class JellyseekManager
{
    private static readonly char[] ExtraInvalidChars = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

    private readonly SlskdClient _slskd;
    private readonly RequestStore _store;
    private readonly ILibraryMonitor _libraryMonitor;
    private readonly ILibraryManager _libraryManager;
    private readonly ILogger<JellyseekManager> _logger;
    private readonly ConcurrentDictionary<Guid, SearchSession> _searches = new();
    private readonly SemaphoreSlim _pollLock = new(1, 1);

    /// <summary>Initializes a new instance of the <see cref="JellyseekManager"/> class.</summary>
    /// <param name="slskd">slskd client.</param>
    /// <param name="store">Request store.</param>
    /// <param name="libraryMonitor">Library monitor.</param>
    /// <param name="libraryManager">Library manager.</param>
    /// <param name="logger">Logger.</param>
    public JellyseekManager(
        SlskdClient slskd,
        RequestStore store,
        ILibraryMonitor libraryMonitor,
        ILibraryManager libraryManager,
        ILogger<JellyseekManager> logger)
    {
        _slskd = slskd;
        _store = store;
        _libraryMonitor = libraryMonitor;
        _libraryManager = libraryManager;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>Starts a Soulseek search.</summary>
    /// <param name="query">Search text.</param>
    /// <param name="user">Jellyfin user.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The new session.</returns>
    public async Task<SearchSession> StartSearchAsync(string query, string user, CancellationToken ct)
    {
        query = (query ?? string.Empty).Trim();
        if (query.Length < 2)
        {
            throw new JellyseekException("Type an artist, album or song to search for.");
        }

        foreach (var old in _searches.Values.Where(s => DateTime.UtcNow - s.Started > TimeSpan.FromHours(2)).ToList())
        {
            _searches.TryRemove(old.Id, out _);
        }

        var session = new SearchSession { Id = Guid.NewGuid(), Query = query, User = user };
        await _slskd.StartSearchAsync(session.Id, query, SearchTimeoutMs(), ct).ConfigureAwait(false);
        _searches[session.Id] = session;
        _logger.LogInformation("Jellyseek: {User} searched for \"{Query}\"", user, query);
        return session;
    }

    /// <summary>Gets a search, collecting its results once slskd has finished.</summary>
    /// <param name="id">Search id.</param>
    /// <param name="user">Jellyfin user.</param>
    /// <param name="isAdmin">Whether the user is an admin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session, or null if unknown.</returns>
    public async Task<SearchSession?> GetSearchAsync(Guid id, string user, bool isAdmin, CancellationToken ct)
    {
        if (!_searches.TryGetValue(id, out var session) || (!isAdmin && session.User != user))
        {
            return null;
        }

        if (session.Complete)
        {
            return session;
        }

        try
        {
            var state = await _slskd.GetSearchAsync(id, ct).ConfigureAwait(false);
            session.ResponseCount = (int)Json.Long(state, "responseCount");
            var complete = Json.Bool(state, "isComplete")
                || (Json.Str(state, "state") ?? string.Empty).Contains("Completed", StringComparison.OrdinalIgnoreCase)
                || DateTime.UtcNow - session.Started > TimeSpan.FromMilliseconds(SearchTimeoutMs() + 30000);

            if (complete)
            {
                var responses = await _slskd.GetSearchResponsesAsync(id, ct).ConfigureAwait(false);
                var config = Config;
                lock (session)
                {
                    if (!session.Complete)
                    {
                        SearchResults.Build(session, responses, config.MinimumQuality, config.MaxResults);
                        session.Complete = true;
                    }
                }

                try
                {
                    await _slskd.DeleteSearchAsync(id, ct).ConfigureAwait(false);
                }
                catch (SlskdException)
                {
                    // Not important; slskd keeps or expires it.
                }
            }
        }
        catch (SlskdException ex)
        {
            session.Error = ex.Message;
            session.Complete = true;
        }

        return session;
    }

    /// <summary>Queues the whole album folder behind a search result.</summary>
    /// <param name="searchId">Search id.</param>
    /// <param name="resultId">Result id.</param>
    /// <param name="user">Jellyfin user.</param>
    /// <param name="isAdmin">Whether the user is an admin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The request.</returns>
    public async Task<DownloadRequest> DownloadAsync(Guid searchId, string resultId, string user, bool isAdmin, CancellationToken ct)
    {
        if (!_searches.TryGetValue(searchId, out var session) || (!isAdmin && session.User != user))
        {
            throw new JellyseekException("That search has expired. Search again.");
        }

        var result = session.Results.FirstOrDefault(r => r.Id == resultId)
            ?? throw new JellyseekException("That result is no longer available. Search again.");

        var root = SearchResults.AlbumRoot(result.Directory);
        var existing = _store.Snapshot().FirstOrDefault(r =>
            RequestStatus.IsActive(r.Status) && r.Username == result.Username && r.Root == root);
        if (existing != null)
        {
            return existing;
        }

        string? note = null;
        var files = await ListFolderAsync(result.Username, root, ct).ConfigureAwait(false);
        if (!files.Any(f => SearchResults.IsAudio(f.Extension)))
        {
            // The peer didn't answer the folder request; fall back to what the search returned.
            files = session.FilesByUser.TryGetValue(result.Username, out var seen)
                ? seen.Where(f => IsSameOrUnder(SearchResults.DirectoryOf(f.Filename), root)).ToList()
                : new List<RemoteFile>();
            if (!files.Any(f => SearchResults.IsAudio(f.Extension)))
            {
                files = result.Files.ToList();
            }

            note = "Couldn't list the whole folder, so only the files that matched the search were queued.";
        }

        files = files
            .Where(f => !f.IsLocked && SearchResults.IsWanted(f.Extension))
            .GroupBy(f => f.Filename, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(f => f.Filename, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (files.Count == 0)
        {
            throw new JellyseekException("There was nothing downloadable in that folder.");
        }

        var payload = new JsonArray();
        foreach (var f in files)
        {
            payload.Add(new JsonObject { ["filename"] = f.Filename, ["size"] = f.Size });
        }

        await _slskd.EnqueueAsync(result.Username, payload, ct).ConfigureAwait(false);

        var request = new DownloadRequest
        {
            Username = result.Username,
            Root = root,
            Title = SearchResults.LeafOf(root),
            Quality = result.Quality,
            RequestedBy = user,
            Message = note,
            Files = files.Select(f => new RequestFile { Filename = f.Filename, Size = f.Size }).ToList(),
        };
        _store.Update(list => list.Add(request));
        _logger.LogInformation(
            "Jellyseek: {User} queued \"{Title}\" ({Count} files) from {Peer}",
            user,
            request.Title,
            request.Files.Count,
            request.Username);
        return request;
    }

    /// <summary>Gets the requests the user may see.</summary>
    /// <param name="user">Jellyfin user.</param>
    /// <param name="isAdmin">Whether the user is an admin.</param>
    /// <returns>Requests, newest first.</returns>
    public List<DownloadRequest> GetRequests(string user, bool isAdmin)
        => _store.Snapshot().Where(r => isAdmin || r.RequestedBy == user).ToList();

    /// <summary>Re-queues the files that failed.</summary>
    /// <param name="id">Request id.</param>
    /// <param name="user">Jellyfin user.</param>
    /// <param name="isAdmin">Whether the user is an admin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task RetryAsync(string id, string user, bool isAdmin, CancellationToken ct)
    {
        var request = Find(id, user, isAdmin);
        var failed = request.Files.Where(f => !IsSucceeded(f.State) && (IsCompleted(f.State) || request.Status == RequestStatus.Failed)).ToList();
        if (failed.Count == 0)
        {
            throw new JellyseekException("There's nothing to retry.");
        }

        var payload = new JsonArray();
        foreach (var f in failed)
        {
            payload.Add(new JsonObject { ["filename"] = f.Filename, ["size"] = f.Size });
        }

        await _slskd.EnqueueAsync(request.Username, payload, ct).ConfigureAwait(false);
        var names = new HashSet<string>(failed.Select(f => f.Filename), StringComparer.Ordinal);
        _store.Update(list =>
        {
            var r = list.FirstOrDefault(x => x.Id == id);
            if (r == null)
            {
                return;
            }

            foreach (var f in r.Files.Where(f => names.Contains(f.Filename)))
            {
                f.State = "Requested";
                f.BytesTransferred = 0;
                f.TransferId = null;
            }

            r.Status = RequestStatus.Queued;
            r.Message = null;
            r.Updated = DateTime.UtcNow;
        });
    }

    /// <summary>Imports a request now, using only the files that succeeded.</summary>
    /// <param name="id">Request id.</param>
    /// <param name="user">Jellyfin user.</param>
    /// <param name="isAdmin">Whether the user is an admin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task ImportAnywayAsync(string id, string user, bool isAdmin, CancellationToken ct)
    {
        var request = Find(id, user, isAdmin);
        if (!request.Files.Any(f => IsSucceeded(f.State)))
        {
            throw new JellyseekException("No files have finished downloading yet.");
        }

        return ImportAsync(id, true, ct);
    }

    /// <summary>Cancels a request's unfinished transfers.</summary>
    /// <param name="id">Request id.</param>
    /// <param name="user">Jellyfin user.</param>
    /// <param name="isAdmin">Whether the user is an admin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task CancelAsync(string id, string user, bool isAdmin, CancellationToken ct)
    {
        var request = Find(id, user, isAdmin);
        foreach (var f in request.Files.Where(f => !IsCompleted(f.State) && !string.IsNullOrEmpty(f.TransferId)))
        {
            try
            {
                await _slskd.CancelDownloadAsync(request.Username, f.TransferId!, true, ct).ConfigureAwait(false);
            }
            catch (SlskdException ex)
            {
                _logger.LogDebug(ex, "Jellyseek: couldn't cancel {File}", f.Filename);
            }
        }

        SetStatus(id, RequestStatus.Cancelled, "Cancelled.", null);
    }

    /// <summary>Removes a finished request from the list.</summary>
    /// <param name="id">Request id.</param>
    /// <param name="user">Jellyfin user.</param>
    /// <param name="isAdmin">Whether the user is an admin.</param>
    public void Dismiss(string id, string user, bool isAdmin)
    {
        var request = Find(id, user, isAdmin);
        if (RequestStatus.IsActive(request.Status))
        {
            throw new JellyseekException("Cancel it first.");
        }

        _store.Update(list => list.RemoveAll(r => r.Id == id));
    }

    /// <summary>After a restart, flags requests that were mid-import.</summary>
    public void RecoverAfterRestart()
    {
        _store.Update(list =>
        {
            foreach (var r in list.Where(r => r.Status == RequestStatus.Importing))
            {
                r.Status = RequestStatus.Failed;
                r.Message = "Jellyfin restarted while this was being imported. Check the folder, then try Import again.";
                r.Updated = DateTime.UtcNow;
            }
        });
    }

    /// <summary>Checks slskd and the two folders.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One line per check.</returns>
    public async Task<List<(string Name, bool Ok, string Detail)>> TestAsync(CancellationToken ct)
    {
        var config = Config;
        var checks = new List<(string Name, bool Ok, string Detail)>();
        try
        {
            var app = await _slskd.GetApplicationAsync(ct).ConfigureAwait(false);
            var server = Json.Prop(app, "server");
            var state = Json.Str(server, "state") ?? string.Empty;
            var version = Json.Str(Json.Prop(app, "version"), "full") ?? Json.Str(Json.Prop(app, "version"), "current") ?? string.Empty;
            var loggedIn = state.Contains("LoggedIn", StringComparison.OrdinalIgnoreCase);
            checks.Add(("slskd", true, "Connected" + (version.Length > 0 ? " (slskd " + version + ")" : string.Empty)
                + (state.Length > 0 ? ". Soulseek: " + state : string.Empty)
                + (state.Length > 0 && !loggedIn ? ". It isn't logged in to Soulseek, so searches will return nothing." : string.Empty)));
        }
        catch (SlskdException ex)
        {
            checks.Add(("slskd", false, ex.Message));
        }

        checks.Add(CheckFolder("Downloads folder", config.DownloadsPath, needWrite: true));
        checks.Add(CheckFolder("Library folder", config.LibraryPath, needWrite: true));
        return checks;
    }

    /// <summary>Updates active requests from slskd and imports finished ones. Called every few seconds.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public async Task PollAsync(CancellationToken ct)
    {
        if (!await _pollLock.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            var active = _store.Snapshot()
                .Where(r => r.Status == RequestStatus.Queued || r.Status == RequestStatus.Downloading)
                .ToList();

            foreach (var group in active.GroupBy(r => r.Username))
            {
                JsonNode? node;
                try
                {
                    node = await _slskd.GetDownloadsAsync(group.Key, ct).ConfigureAwait(false);
                }
                catch (SlskdException ex)
                {
                    _logger.LogDebug(ex, "Jellyseek: couldn't read transfers for {Peer}", group.Key);
                    continue;
                }

                var transfers = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
                foreach (var t in Json.FindObjectsWith(node, "filename", "state"))
                {
                    var name = Json.Str(t, "filename");
                    if (name == null)
                    {
                        continue;
                    }

                    if (!transfers.TryGetValue(name, out var current) || Rank(Json.Str(t, "state")) > Rank(Json.Str(current, "state")))
                    {
                        transfers[name] = t;
                    }
                }

                foreach (var request in group)
                {
                    var import = false;
                    _store.Update(list =>
                    {
                        var r = list.FirstOrDefault(x => x.Id == request.Id);
                        if (r == null || (r.Status != RequestStatus.Queued && r.Status != RequestStatus.Downloading))
                        {
                            return;
                        }

                        foreach (var f in r.Files)
                        {
                            if (transfers.TryGetValue(f.Filename, out var t))
                            {
                                f.TransferId = Json.Str(t, "id") ?? f.TransferId;
                                f.State = Json.Str(t, "state") ?? f.State;
                                f.BytesTransferred = Json.Long(t, "bytesTransferred");
                                f.PlaceInQueue = Json.Long(t, "placeInQueue");
                            }
                        }

                        if (r.Files.All(f => IsCompleted(f.State)))
                        {
                            if (r.Files.All(f => IsSucceeded(f.State)))
                            {
                                r.Status = RequestStatus.Importing;
                                r.Message = "Moving files into the library…";
                                import = true;
                            }
                            else
                            {
                                var failed = r.Files.Count(f => !IsSucceeded(f.State));
                                r.Status = RequestStatus.Failed;
                                r.Message = failed + " of " + r.Files.Count
                                    + " files failed. Retry them, or import the ones that finished.";
                            }
                        }
                        else
                        {
                            var moving = r.Files.Any(f =>
                                f.State.Contains("InProgress", StringComparison.OrdinalIgnoreCase)
                                || f.State.Contains("Initializing", StringComparison.OrdinalIgnoreCase)
                                || IsSucceeded(f.State));
                            r.Status = moving ? RequestStatus.Downloading : RequestStatus.Queued;
                        }

                        r.Updated = DateTime.UtcNow;
                    });

                    if (import)
                    {
                        await ImportAsync(request.Id, false, ct).ConfigureAwait(false);
                    }
                }
            }
        }
        finally
        {
            _pollLock.Release();
        }
    }

    private async Task ImportAsync(string id, bool succeededOnly, CancellationToken ct)
    {
        var request = _store.Snapshot().FirstOrDefault(r => r.Id == id);
        if (request == null)
        {
            return;
        }

        SetStatus(id, RequestStatus.Importing, "Moving files into the library…", null);
        try
        {
            var config = Config;
            if (string.IsNullOrWhiteSpace(config.DownloadsPath) || string.IsNullOrWhiteSpace(config.LibraryPath))
            {
                throw new JellyseekException("Set the downloads folder and the library folder in Jellyseek's settings, then press Import.");
            }

            if (!Directory.Exists(config.DownloadsPath))
            {
                throw new JellyseekException("Jellyfin can't see the downloads folder " + config.DownloadsPath + ".");
            }

            var files = request.Files.Where(f => !succeededOnly || IsSucceeded(f.State)).ToList();

            // slskd reports a file as finished a moment before it moves it out of its incomplete folder.
            var located = new Dictionary<RequestFile, string>();
            for (var attempt = 0; attempt < 20 && located.Count < files.Count; attempt++)
            {
                List<string>? index = null;
                var used = new HashSet<string>(located.Values, StringComparer.Ordinal);
                foreach (var f in files.Where(f => !located.ContainsKey(f)))
                {
                    var path = Locate(config.DownloadsPath, f, used, ref index);
                    if (path != null)
                    {
                        located[f] = path;
                        used.Add(path);
                    }
                }

                if (located.Count < files.Count)
                {
                    await Task.Delay(1500, ct).ConfigureAwait(false);
                }
            }

            if (located.Count == 0)
            {
                throw new JellyseekException(
                    "The files finished downloading but weren't found in " + config.DownloadsPath
                    + ". Check that this is slskd's downloads folder as Jellyfin sees it.");
            }

            string? artist = null;
            string? album = null;
            var firstAudio = located
                .Where(p => SearchResults.IsAudio(Path.GetExtension(p.Value).TrimStart('.')))
                .OrderBy(p => p.Key.Filename, StringComparer.OrdinalIgnoreCase)
                .Select(p => p.Value)
                .FirstOrDefault();
            if (config.OrganizeByTags && firstAudio != null)
            {
                (artist, album) = TagReader.Read(firstAudio);
            }

            var relative = artist != null && album != null
                ? Path.Combine(SafeName(artist), SafeName(album))
                : SafeName(request.Title);
            var destination = UniqueFolder(Path.Combine(config.LibraryPath, relative));
            Directory.CreateDirectory(destination);

            var sourceFolders = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (file, source) in located)
            {
                var sub = SubFolder(file.Filename, request.Root);
                var folder = sub.Length == 0 ? destination : Path.Combine(destination, sub);
                Directory.CreateDirectory(folder);
                var target = UniqueFile(Path.Combine(folder, Path.GetFileName(source)));
                File.Move(source, target);
                var parent = Path.GetDirectoryName(source);
                if (parent != null)
                {
                    sourceFolders.Add(parent);
                }
            }

            RemoveEmptyFolders(sourceFolders, config.DownloadsPath);
            NotifyLibrary(destination);

            if (config.CleanUpTransfers)
            {
                foreach (var f in request.Files.Where(f => !string.IsNullOrEmpty(f.TransferId)))
                {
                    try
                    {
                        await _slskd.CancelDownloadAsync(request.Username, f.TransferId!, true, ct).ConfigureAwait(false);
                    }
                    catch (SlskdException)
                    {
                        // Only tidying up.
                    }
                }
            }

            var missing = files.Count - located.Count;
            var skipped = request.Files.Count - files.Count;
            var message = new StringBuilder();
            if (missing > 0)
            {
                message.Append(missing).Append(" file(s) couldn't be found and were left in the downloads folder. ");
            }

            if (skipped > 0)
            {
                message.Append(skipped).Append(" file(s) that didn't download were skipped.");
            }

            SetStatus(id, RequestStatus.Done, message.Length > 0 ? message.ToString().Trim() : null, destination);
            _logger.LogInformation("Jellyseek: imported \"{Title}\" into {Destination}", request.Title, destination);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Jellyseek: import of \"{Title}\" failed", request.Title);
            SetStatus(id, RequestStatus.Failed, "Import failed: " + ex.Message, null);
        }
    }

    private void NotifyLibrary(string path)
    {
        try
        {
            _libraryMonitor.ReportFileSystemChanged(path);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Jellyseek: couldn't report {Path} to the library; queuing a library scan", path);
            try
            {
                _libraryManager.QueueLibraryScan();
            }
            catch (Exception inner)
            {
                _logger.LogWarning(inner, "Jellyseek: couldn't queue a library scan");
            }
        }
    }

    private async Task<List<RemoteFile>> ListFolderAsync(string username, string root, CancellationToken ct)
    {
        var files = new List<RemoteFile>();
        JsonNode? node;
        try
        {
            node = await _slskd.GetDirectoryAsync(username, root, ct).ConfigureAwait(false);
        }
        catch (SlskdException ex)
        {
            _logger.LogInformation("Jellyseek: {Peer} didn't list {Folder}: {Message}", username, root, ex.Message);
            return files;
        }

        // slskd returns a list of folders (the folder and, from some clients, its subfolders).
        foreach (var folder in Json.FindObjectsWith(node, "files"))
        {
            var name = Json.Str(folder, "name") ?? Json.Str(folder, "directory") ?? root;
            if (!IsSameOrUnder(name, root))
            {
                continue;
            }

            foreach (var item in Json.Items(Json.Prop(folder, "files")))
            {
                var f = SearchResults.ParseFile(item, name);
                if (f != null)
                {
                    files.Add(f);
                }
            }
        }

        return files;
    }

    private DownloadRequest Find(string id, string user, bool isAdmin)
    {
        var request = _store.Snapshot().FirstOrDefault(r => r.Id == id);
        if (request == null || (!isAdmin && request.RequestedBy != user))
        {
            throw new JellyseekException("That request doesn't exist any more.");
        }

        return request;
    }

    private void SetStatus(string id, string status, string? message, string? destination)
    {
        _store.Update(list =>
        {
            var r = list.FirstOrDefault(x => x.Id == id);
            if (r == null)
            {
                return;
            }

            r.Status = status;
            r.Message = message;
            if (destination != null)
            {
                r.Destination = destination;
            }

            r.Updated = DateTime.UtcNow;
        });
    }

    private static int SearchTimeoutMs() => Math.Clamp(Config.SearchTimeoutSeconds, 5, 120) * 1000;

    private static bool IsCompleted(string? state) =>
        state != null && state.Contains("Completed", StringComparison.OrdinalIgnoreCase);

    private static bool IsSucceeded(string? state) =>
        state != null && state.Contains("Succeeded", StringComparison.OrdinalIgnoreCase);

    // When slskd lists a file more than once (e.g. after a retry), prefer success, then an active transfer.
    private static int Rank(string? state) => IsSucceeded(state) ? 3 : !IsCompleted(state) ? 2 : 1;

    private static bool IsSameOrUnder(string folder, string root)
    {
        var f = folder.TrimEnd('\\');
        var r = root.TrimEnd('\\');
        return string.Equals(f, r, StringComparison.OrdinalIgnoreCase)
            || f.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase);
    }

    private static string SubFolder(string remoteFile, string root)
    {
        var dir = SearchResults.DirectoryOf(remoteFile).TrimEnd('\\');
        var r = root.TrimEnd('\\');
        if (!dir.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var parts = dir.Substring(r.Length + 1)
            .Split('\\', StringSplitOptions.RemoveEmptyEntries)
            .Select(SafeName)
            .ToArray();
        return parts.Length == 0 ? string.Empty : Path.Combine(parts);
    }

    private static string? Locate(string downloads, RequestFile file, HashSet<string> used, ref List<string>? index)
    {
        var name = SearchResults.LeafOf(file.Filename);
        var folder = SearchResults.LeafOf(SearchResults.DirectoryOf(file.Filename));

        foreach (var direct in new[] { Path.Combine(downloads, folder, name), Path.Combine(downloads, name) })
        {
            if (!used.Contains(direct) && File.Exists(direct) && SizeMatches(direct, file.Size))
            {
                return direct;
            }
        }

        index ??= ListFiles(downloads);
        var stem = Path.GetFileNameWithoutExtension(name);
        var ext = Path.GetExtension(name);
        string? nameMatch = null;
        string? looseMatch = null;
        foreach (var path in index)
        {
            if (used.Contains(path) || !SizeMatches(path, file.Size))
            {
                continue;
            }

            var fileName = Path.GetFileName(path);
            var parentName = Path.GetFileName(Path.GetDirectoryName(path) ?? string.Empty);
            var sameFolder = string.Equals(Simplify(parentName), Simplify(folder), StringComparison.Ordinal);
            if (string.Equals(fileName, name, StringComparison.OrdinalIgnoreCase))
            {
                if (sameFolder)
                {
                    return path;
                }

                nameMatch ??= path;
            }
            else if (sameFolder
                && (fileName.StartsWith(stem, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetExtension(fileName), ext, StringComparison.OrdinalIgnoreCase)))
            {
                // slskd may rename a file that already existed, or replace characters it can't use.
                looseMatch ??= path;
            }
        }

        return nameMatch ?? looseMatch;
    }

    private static List<string> ListFiles(string root)
    {
        try
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
            return Directory.EnumerateFiles(root, "*", options)
                .Where(p => !p.Contains("incomplete", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        catch (Exception)
        {
            return new List<string>();
        }
    }

    private static bool SizeMatches(string path, long size)
    {
        if (size <= 0)
        {
            return true;
        }

        try
        {
            return new FileInfo(path).Length == size;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string Simplify(string name)
        => new string(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static string SafeName(string name)
    {
        var invalid = new HashSet<char>(Path.GetInvalidFileNameChars().Concat(ExtraInvalidChars));
        var cleaned = new string(name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray());
        cleaned = string.Join(' ', cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim().TrimEnd('.').Trim();
        if (cleaned.Length > 150)
        {
            cleaned = cleaned.Substring(0, 150).Trim();
        }

        return cleaned.Length == 0 || cleaned == "." || cleaned == ".." ? "Unknown" : cleaned;
    }

    private static string UniqueFolder(string path)
    {
        if (!Directory.Exists(path) || !Directory.EnumerateFileSystemEntries(path).Any())
        {
            return path;
        }

        for (var i = 2; i < 1000; i++)
        {
            var candidate = path + " (" + i + ")";
            if (!Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return path + " (" + Guid.NewGuid().ToString("N").Substring(0, 6) + ")";
    }

    private static string UniqueFile(string path)
    {
        if (!File.Exists(path))
        {
            return path;
        }

        var folder = Path.GetDirectoryName(path) ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (var i = 2; i < 1000; i++)
        {
            var candidate = Path.Combine(folder, stem + " (" + i + ")" + ext);
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }

        return Path.Combine(folder, stem + " (" + Guid.NewGuid().ToString("N").Substring(0, 6) + ")" + ext);
    }

    private void RemoveEmptyFolders(IEnumerable<string> folders, string downloadsRoot)
    {
        var root = Path.GetFullPath(downloadsRoot).TrimEnd(Path.DirectorySeparatorChar);
        foreach (var start in folders)
        {
            var dir = Path.GetFullPath(start).TrimEnd(Path.DirectorySeparatorChar);
            while (dir.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                try
                {
                    if (!Directory.Exists(dir) || Directory.EnumerateFileSystemEntries(dir).Any())
                    {
                        break;
                    }

                    Directory.Delete(dir);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Jellyseek: couldn't remove empty folder {Folder}", dir);
                    break;
                }

                dir = Path.GetDirectoryName(dir) ?? root;
            }
        }
    }

    private static (string Name, bool Ok, string Detail) CheckFolder(string label, string path, bool needWrite)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return (label, false, "Not set.");
        }

        if (!Directory.Exists(path))
        {
            return (label, false, "Jellyfin can't see " + path + ". Check the path, and that Jellyfin has access to it.");
        }

        if (!needWrite)
        {
            return (label, true, path);
        }

        try
        {
            var probe = Path.Combine(path, ".jellyseek-write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return (label, true, path + " (writable)");
        }
        catch (Exception ex)
        {
            return (label, false, "Jellyfin can't write to " + path + ": " + ex.Message);
        }
    }
}
