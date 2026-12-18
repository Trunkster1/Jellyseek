using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Jellyseek.Configuration;

/// <summary>
/// Jellyseek settings. Edited from the Jellyseek page in the Jellyfin dashboard.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets the slskd base URL, for example http://localhost:5030.</summary>
    public string SlskdUrl { get; set; } = "http://localhost:5030";

    /// <summary>Gets or sets an slskd API key with the readwrite role.</summary>
    public string SlskdApiKey { get; set; } = string.Empty;

    /// <summary>Gets or sets slskd's completed downloads folder, as Jellyfin sees it.</summary>
    public string DownloadsPath { get; set; } = string.Empty;

    /// <summary>Gets or sets the folder downloads are moved into (inside a Jellyfin music library).</summary>
    public string LibraryPath { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether to file albums as Artist/Album using their tags.</summary>
    public bool OrganizeByTags { get; set; } = true;

    /// <summary>Gets or sets how long a Soulseek search runs, in seconds.</summary>
    public int SearchTimeoutSeconds { get; set; } = 15;

    /// <summary>Gets or sets the maximum number of results shown.</summary>
    public int MaxResults { get; set; } = 50;

    /// <summary>Gets or sets the minimum quality shown: "any", "lossy256" or "lossless".</summary>
    public string MinimumQuality { get; set; } = "any";

    /// <summary>Gets or sets a value indicating whether non-admin users may request music.</summary>
    public bool AllowNonAdmins { get; set; }

    /// <summary>Gets or sets a value indicating whether to add a Jellyseek button to the web interface.</summary>
    public bool ShowButton { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to clear finished transfers from slskd after importing.</summary>
    public bool CleanUpTransfers { get; set; } = true;
}
