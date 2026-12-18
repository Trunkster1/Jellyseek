using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Jellyseek.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.Jellyseek;

/// <summary>
/// Jellyseek: search Soulseek (through slskd) from Jellyfin and download whole albums into a music library.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>The plugin's fixed id.</summary>
    public const string PluginGuid = "a29226c3-9596-4732-b010-edf49a33c6fb";

    /// <summary>Initializes a new instance of the <see cref="Plugin"/> class.</summary>
    /// <param name="applicationPaths">Application paths.</param>
    /// <param name="xmlSerializer">XML serializer.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <summary>Gets the current plugin instance.</summary>
    public static Plugin? Instance { get; private set; }

    /// <inheritdoc />
    public override string Name => "Jellyseek";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse(PluginGuid);

    /// <inheritdoc />
    public override string Description =>
        "Search Soulseek through slskd, pick a result and download the whole album into your music library.";

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
    {
        return new[]
        {
            new PluginPageInfo
            {
                Name = "Jellyseek",
                DisplayName = "Jellyseek",
                EmbeddedResourcePath = GetType().Namespace + ".Web.jellyseek.html",
                EnableInMainMenu = true,
                MenuIcon = "library_add"
            }
        };
    }
}
