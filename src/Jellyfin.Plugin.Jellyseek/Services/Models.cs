using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.Jellyseek.Services;

/// <summary>A file in a remote folder.</summary>
public class RemoteFile
{
    /// <summary>Gets or sets the full remote path (backslash-separated).</summary>
    public string Filename { get; set; } = string.Empty;

    /// <summary>Gets or sets the size in bytes.</summary>
    public long Size { get; set; }

    /// <summary>Gets or sets the extension, lower case, without the dot.</summary>
    public string Extension { get; set; } = string.Empty;

    /// <summary>Gets or sets the bitrate in kbps (0 if unknown).</summary>
    public int BitRate { get; set; }

    /// <summary>Gets or sets the bit depth (0 if unknown).</summary>
    public int BitDepth { get; set; }

    /// <summary>Gets or sets the sample rate in Hz (0 if unknown).</summary>
    public int SampleRate { get; set; }

    /// <summary>Gets or sets the length in seconds (0 if unknown).</summary>
    public int Length { get; set; }

    /// <summary>Gets or sets a value indicating whether the file is locked (not downloadable).</summary>
    public bool IsLocked { get; set; }
}

/// <summary>One folder from one user that matched a search.</summary>
public class SearchResult
{
    /// <summary>Gets or sets the result id within its search.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the Soulseek username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the remote folder.</summary>
    public string Directory { get; set; } = string.Empty;

    /// <summary>Gets or sets the display name of the folder.</summary>
    public string FolderName { get; set; } = string.Empty;

    /// <summary>Gets or sets the parent folder name, for context.</summary>
    public string ParentName { get; set; } = string.Empty;

    /// <summary>Gets or sets how many files in the folder matched.</summary>
    public int MatchedCount { get; set; }

    /// <summary>Gets or sets a few of the matched file names.</summary>
    public List<string> MatchedNames { get; set; } = new();

    /// <summary>Gets or sets the total size of the matched files.</summary>
    public long MatchedSize { get; set; }

    /// <summary>Gets or sets a short quality label, e.g. "FLAC 24/96".</summary>
    public string Quality { get; set; } = string.Empty;

    /// <summary>Gets or sets the quality tier (4 hi-res lossless … 0 low lossy).</summary>
    public int Tier { get; set; }

    /// <summary>Gets or sets a value indicating whether the user has a free upload slot.</summary>
    public bool FreeSlot { get; set; }

    /// <summary>Gets or sets the user's upload queue length.</summary>
    public long QueueLength { get; set; }

    /// <summary>Gets or sets the user's upload speed in bytes per second.</summary>
    public long UploadSpeed { get; set; }

    /// <summary>Gets the matched files (server side only).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public List<RemoteFile> Files { get; } = new();
}

/// <summary>A running or finished search.</summary>
public class SearchSession
{
    /// <summary>Gets or sets the search id.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the search text.</summary>
    public string Query { get; set; } = string.Empty;

    /// <summary>Gets or sets who started it.</summary>
    public string User { get; set; } = string.Empty;

    /// <summary>Gets or sets when it started.</summary>
    public DateTime Started { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets a value indicating whether it has finished.</summary>
    public bool Complete { get; set; }

    /// <summary>Gets or sets how many users responded so far.</summary>
    public int ResponseCount { get; set; }

    /// <summary>Gets or sets an error message, if it failed.</summary>
    public string? Error { get; set; }

    /// <summary>Gets or sets the results, best first.</summary>
    public List<SearchResult> Results { get; set; } = new();

    /// <summary>Gets all files seen per user (for folder fallback), server side only.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Dictionary<string, List<RemoteFile>> FilesByUser { get; } = new(StringComparer.Ordinal);
}

/// <summary>A file in a download request.</summary>
public class RequestFile
{
    /// <summary>Gets or sets the full remote path.</summary>
    public string Filename { get; set; } = string.Empty;

    /// <summary>Gets or sets the size in bytes.</summary>
    public long Size { get; set; }

    /// <summary>Gets or sets slskd's transfer id.</summary>
    public string? TransferId { get; set; }

    /// <summary>Gets or sets slskd's transfer state, e.g. "Completed, Succeeded".</summary>
    public string State { get; set; } = "Requested";

    /// <summary>Gets or sets the bytes transferred.</summary>
    public long BytesTransferred { get; set; }

    /// <summary>Gets or sets the place in the remote queue, if known.</summary>
    public long PlaceInQueue { get; set; }
}

/// <summary>A whole-album download.</summary>
public class DownloadRequest
{
    /// <summary>Gets or sets the request id.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Gets or sets the Soulseek username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the remote album folder.</summary>
    public string Root { get; set; } = string.Empty;

    /// <summary>Gets or sets the display title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the quality label from the search.</summary>
    public string Quality { get; set; } = string.Empty;

    /// <summary>Gets or sets the Jellyfin user who asked for it.</summary>
    public string RequestedBy { get; set; } = string.Empty;

    /// <summary>Gets or sets when it was requested.</summary>
    public DateTime Created { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets when it last changed.</summary>
    public DateTime Updated { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets the status: Queued, Downloading, Importing, Done, Failed, Cancelled.</summary>
    public string Status { get; set; } = RequestStatus.Queued;

    /// <summary>Gets or sets a message for the user.</summary>
    public string? Message { get; set; }

    /// <summary>Gets or sets where the album was filed.</summary>
    public string? Destination { get; set; }

    /// <summary>Gets or sets the files.</summary>
    public List<RequestFile> Files { get; set; } = new();
}

/// <summary>Request status names.</summary>
public static class RequestStatus
{
    /// <summary>Queued in slskd, nothing transferred yet.</summary>
    public const string Queued = "Queued";

    /// <summary>Transferring.</summary>
    public const string Downloading = "Downloading";

    /// <summary>Moving into the library.</summary>
    public const string Importing = "Importing";

    /// <summary>In the library.</summary>
    public const string Done = "Done";

    /// <summary>Some or all files failed.</summary>
    public const string Failed = "Failed";

    /// <summary>Cancelled by the user.</summary>
    public const string Cancelled = "Cancelled";

    /// <summary>Whether the request is still being worked on.</summary>
    /// <param name="status">Status.</param>
    /// <returns>True if active.</returns>
    public static bool IsActive(string status)
        => status == Queued || status == Downloading || status == Importing;
}
