using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Jellyseek.Services;

/// <summary>Keeps download requests in memory and in a JSON file in the plugin's data folder.</summary>
public class RequestStore
{
    private const int MaxKept = 300;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly object _lock = new();
    private readonly ILogger<RequestStore> _logger;
    private readonly string _file;
    private List<DownloadRequest>? _requests;

    /// <summary>Initializes a new instance of the <see cref="RequestStore"/> class.</summary>
    /// <param name="paths">Application paths.</param>
    /// <param name="logger">Logger.</param>
    public RequestStore(IApplicationPaths paths, ILogger<RequestStore> logger)
    {
        _logger = logger;
        _file = Path.Combine(paths.PluginConfigurationsPath, "Jellyseek", "requests.json");
    }

    /// <summary>Runs an action while holding the store lock, then saves.</summary>
    /// <param name="action">Action.</param>
    public void Update(Action<List<DownloadRequest>> action)
    {
        lock (_lock)
        {
            action(Load());
            Save();
        }
    }

    /// <summary>Gets a copy of the requests, newest first.</summary>
    /// <returns>The requests.</returns>
    public List<DownloadRequest> Snapshot()
    {
        lock (_lock)
        {
            // Deep copy through JSON so callers can't change shared state.
            var json = JsonSerializer.Serialize(Load());
            return (JsonSerializer.Deserialize<List<DownloadRequest>>(json) ?? new List<DownloadRequest>())
                .OrderByDescending(r => r.Created)
                .ToList();
        }
    }

    private List<DownloadRequest> Load()
    {
        if (_requests != null)
        {
            return _requests;
        }

        try
        {
            if (File.Exists(_file))
            {
                _requests = JsonSerializer.Deserialize<List<DownloadRequest>>(File.ReadAllText(_file));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Jellyseek: couldn't read {File}; starting with an empty list", _file);
        }

        _requests ??= new List<DownloadRequest>();
        return _requests;
    }

    private void Save()
    {
        if (_requests == null)
        {
            return;
        }

        try
        {
            if (_requests.Count > MaxKept)
            {
                var keep = _requests
                    .OrderByDescending(r => RequestStatus.IsActive(r.Status))
                    .ThenByDescending(r => r.Created)
                    .Take(MaxKept)
                    .ToList();
                _requests.Clear();
                _requests.AddRange(keep);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var temp = _file + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(_requests, JsonOptions));
            File.Move(temp, _file, true);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Jellyseek: couldn't save {File}", _file);
        }
    }
}
