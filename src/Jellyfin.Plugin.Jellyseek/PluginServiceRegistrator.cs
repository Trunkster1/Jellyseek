using Jellyfin.Plugin.Jellyseek.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Jellyseek;

/// <summary>Registers Jellyseek's services with the server.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddHttpClient("Jellyseek");
        serviceCollection.AddSingleton<SlskdClient>();
        serviceCollection.AddSingleton<RequestStore>();
        serviceCollection.AddSingleton<JellyseekManager>();
        serviceCollection.AddHostedService<DownloadMonitor>();
        serviceCollection.AddHostedService<WebInjection>();
    }
}
