using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Jellyseek.Services;

/// <summary>Turns slskd search responses into album-folder results, and handles remote paths.</summary>
public static class SearchResults
{
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "flac", "mp3", "m4a", "aac", "ogg", "oga", "opus", "wav", "aiff", "aif", "ape", "wv", "dsf", "dff", "alac", "wma", "mka"
    };

    private static readonly HashSet<string> LosslessExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "flac", "wav", "aiff", "aif", "ape", "wv", "dsf", "dff", "alac"
    };

    private static readonly HashSet<string> ExtraExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "jpg", "jpeg", "png", "webp", "cue", "log", "lrc"
    };

    private static readonly Regex DiscFolder = new(
        @"^(cd|disc|disk|dvd|side)[\s._-]*\d{1,2}\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Whether the file is audio.</summary>
    /// <param name="ext">Extension.</param>
    /// <returns>True for audio.</returns>
    public static bool IsAudio(string ext) => AudioExtensions.Contains(ext);

    /// <summary>Whether the file should come along with an album (audio, artwork, cue, log, lyrics).</summary>
    /// <param name="ext">Extension.</param>
    /// <returns>True if wanted.</returns>
    public static bool IsWanted(string ext) => AudioExtensions.Contains(ext) || ExtraExtensions.Contains(ext);

    /// <summary>The folder part of a remote path.</summary>
    /// <param name="path">Remote path.</param>
    /// <returns>The folder.</returns>
    public static string DirectoryOf(string path)
    {
        var i = path.LastIndexOfAny(new[] { '\\', '/' });
        return i > 0 ? path.Substring(0, i) : string.Empty;
    }

    /// <summary>The last segment of a remote path.</summary>
    /// <param name="path">Remote path.</param>
    /// <returns>The last segment.</returns>
    public static string LeafOf(string path)
    {
        var trimmed = path.TrimEnd('\\', '/');
        var i = trimmed.LastIndexOfAny(new[] { '\\', '/' });
        return i >= 0 ? trimmed.Substring(i + 1) : trimmed;
    }

    /// <summary>Whether a folder name looks like "CD1", "Disc 2" etc.</summary>
    /// <param name="name">Folder name.</param>
    /// <returns>True if it's a disc folder.</returns>
    public static bool IsDiscFolder(string name) => DiscFolder.IsMatch(name.Trim());

    /// <summary>The album folder for a matched folder: its parent if the folder is a disc folder.</summary>
    /// <param name="directory">Matched remote folder.</param>
    /// <returns>The album root.</returns>
    public static string AlbumRoot(string directory)
    {
        var leaf = LeafOf(directory);
        var parent = DirectoryOf(directory);
        return IsDiscFolder(leaf) && parent.Length > 0 ? parent : directory;
    }

    /// <summary>Reads a file entry from slskd JSON.</summary>
    /// <param name="node">The file object.</param>
    /// <param name="folder">Folder to prefix when the entry only has a bare name.</param>
    /// <returns>The file, or null.</returns>
    public static RemoteFile? ParseFile(JsonNode? node, string? folder = null)
    {
        var name = Json.Str(node, "filename");
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        if (!string.IsNullOrEmpty(folder) && name.IndexOf('\\', StringComparison.Ordinal) < 0)
        {
            name = folder.TrimEnd('\\') + "\\" + name;
        }

        var ext = (Json.Str(node, "extension") ?? string.Empty).TrimStart('.');
        if (string.IsNullOrEmpty(ext))
        {
            var leaf = LeafOf(name);
            var dot = leaf.LastIndexOf('.');
            ext = dot >= 0 ? leaf.Substring(dot + 1) : string.Empty;
        }

        return new RemoteFile
        {
            Filename = name,
            Size = Json.Long(node, "size"),
            Extension = ext.ToLowerInvariant(),
            BitRate = (int)Json.Long(node, "bitRate"),
            BitDepth = (int)Json.Long(node, "bitDepth"),
            SampleRate = (int)Json.Long(node, "sampleRate"),
            Length = (int)Json.Long(node, "length"),
            IsLocked = Json.Bool(node, "isLocked"),
        };
    }

    /// <summary>Quality tier of one file: 4 hi-res lossless, 3 lossless, 2 lossy 256k+, 1 lossy 160k+ or unknown, 0 low.</summary>
    /// <param name="f">File.</param>
    /// <returns>The tier.</returns>
    public static int Tier(RemoteFile f)
    {
        if (IsLossless(f))
        {
            return f.BitDepth > 16 || f.SampleRate > 48000 ? 4 : 3;
        }

        if (f.BitRate <= 0)
        {
            return 1;
        }

        if (f.BitRate >= 256)
        {
            return 2;
        }

        return f.BitRate >= 160 ? 1 : 0;
    }

    /// <summary>Short quality label, e.g. "FLAC 24/96" or "MP3 320".</summary>
    /// <param name="f">File.</param>
    /// <returns>The label.</returns>
    public static string Label(RemoteFile f)
    {
        var name = f.Extension.ToUpperInvariant();
        if (IsLossless(f))
        {
            if (f.BitDepth > 0 && f.SampleRate > 0)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1}/{2:0.#}",
                    name,
                    f.BitDepth,
                    f.SampleRate / 1000.0);
            }

            return name;
        }

        return f.BitRate > 0 ? name + " " + f.BitRate.ToString(CultureInfo.InvariantCulture) : name;
    }

    /// <summary>Groups slskd responses into one result per user folder, best first.</summary>
    /// <param name="session">Session to fill.</param>
    /// <param name="responses">slskd responses array.</param>
    /// <param name="minimumQuality">"any", "lossy256" or "lossless".</param>
    /// <param name="maxResults">Maximum results.</param>
    public static void Build(SearchSession session, JsonNode? responses, string minimumQuality, int maxResults)
    {
        var minTier = minimumQuality switch
        {
            "lossless" => 3,
            "lossy256" => 2,
            _ => 0
        };

        var results = new List<SearchResult>();
        foreach (var response in Json.Items(responses))
        {
            var username = Json.Str(response, "username");
            if (string.IsNullOrEmpty(username))
            {
                continue;
            }

            var free = Json.Bool(response, "hasFreeUploadSlot");
            var queue = Json.Long(response, "queueLength");
            var speed = Json.Long(response, "uploadSpeed");

            var files = new List<RemoteFile>();
            foreach (var node in Json.Items(Json.Prop(response, "files")))
            {
                var f = ParseFile(node);
                if (f != null && !f.IsLocked)
                {
                    files.Add(f);
                }
            }

            if (!session.FilesByUser.TryGetValue(username, out var all))
            {
                all = new List<RemoteFile>();
                session.FilesByUser[username] = all;
            }

            all.AddRange(files);

            foreach (var group in files.Where(f => IsAudio(f.Extension)).GroupBy(f => DirectoryOf(f.Filename)))
            {
                var audio = group.ToList();
                var tiers = audio.Select(Tier).ToList();
                var tier = tiers.Min();
                if (tier < minTier)
                {
                    continue;
                }

                var labels = audio.Select(Label).Distinct(StringComparer.Ordinal).ToList();
                var formats = audio.Select(a => a.Extension).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                var leaf = LeafOf(group.Key);
                var parentPath = DirectoryOf(group.Key);
                var result = new SearchResult
                {
                    Username = username,
                    Directory = group.Key,
                    FolderName = IsDiscFolder(leaf) && parentPath.Length > 0 ? LeafOf(parentPath) + " / " + leaf : leaf,
                    ParentName = LeafOf(IsDiscFolder(leaf) && parentPath.Length > 0 ? DirectoryOf(parentPath) : parentPath),
                    MatchedCount = audio.Count,
                    MatchedNames = audio.Select(a => LeafOf(a.Filename)).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Take(6).ToList(),
                    MatchedSize = audio.Sum(a => a.Size),
                    Quality = formats > 1 ? "Mixed" : (labels.Count == 1 ? labels[0] : labels.OrderByDescending(l => l, StringComparer.Ordinal).First()),
                    Tier = tier,
                    FreeSlot = free,
                    QueueLength = queue,
                    UploadSpeed = speed,
                };
                result.Files.AddRange(audio);
                results.Add(result);
            }
        }

        session.Results = results
            .OrderByDescending(r => r.Tier)
            .ThenByDescending(r => r.FreeSlot)
            .ThenByDescending(r => r.MatchedCount)
            .ThenBy(r => r.QueueLength)
            .ThenByDescending(r => r.UploadSpeed)
            .Take(Math.Clamp(maxResults, 5, 500))
            .ToList();

        for (var i = 0; i < session.Results.Count; i++)
        {
            session.Results[i].Id = i.ToString(CultureInfo.InvariantCulture);
        }
    }

    private static bool IsLossless(RemoteFile f)
    {
        if (LosslessExtensions.Contains(f.Extension))
        {
            return true;
        }

        // m4a can be ALAC (lossless) or AAC; only ALAC reports a bit depth.
        return string.Equals(f.Extension, "m4a", StringComparison.OrdinalIgnoreCase) && f.BitDepth > 0;
    }
}
