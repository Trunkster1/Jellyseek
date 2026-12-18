using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Jellyseek.Services;

/// <summary>Checks slskd every few seconds and imports albums when they finish.</summary>
public class DownloadMonitor : BackgroundService
{
    private readonly JellyseekManager _manager;
    private readonly ILogger<DownloadMonitor> _logger;

    /// <summary>Initializes a new instance of the <see cref="DownloadMonitor"/> class.</summary>
    /// <param name="manager">Manager.</param>
    /// <param name="logger">Logger.</param>
    public DownloadMonitor(JellyseekManager manager, ILogger<DownloadMonitor> logger)
    {
        _manager = manager;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            _manager.RecoverAfterRestart();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Jellyseek: couldn't check requests after startup");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _manager.PollAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Jellyseek: error while checking downloads");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
