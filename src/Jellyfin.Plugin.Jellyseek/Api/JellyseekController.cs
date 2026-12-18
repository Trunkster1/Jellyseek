using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Jellyseek.Configuration;
using Jellyfin.Plugin.Jellyseek.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Jellyseek.Api;

/// <summary>Jellyseek's HTTP API, used by its web page.</summary>
[ApiController]
[Route("Jellyseek")]
[Authorize]
public class JellyseekController : ControllerBase
{
    private static readonly JsonSerializerOptions CamelCase = new(JsonSerializerDefaults.Web);

    private readonly JellyseekManager _manager;

    /// <summary>Initializes a new instance of the <see cref="JellyseekController"/> class.</summary>
    /// <param name="manager">Manager.</param>
    public JellyseekController(JellyseekManager manager)
    {
        _manager = manager;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    private bool IsAdmin => User.IsInRole("Administrator");

    private bool IsAllowed => IsAdmin || Config.AllowNonAdmins;

    private string UserName => User.Identity?.Name ?? string.Empty;

    /// <summary>The script for the Jellyseek page and button.</summary>
    /// <returns>JavaScript.</returns>
    [HttpGet("ClientScript")]
    [AllowAnonymous]
    public ActionResult GetClientScript()
    {
        var stream = typeof(Plugin).Assembly.GetManifestResourceStream(typeof(Plugin).Namespace + ".Web.jellyseek.js");
        if (stream == null)
        {
            return NotFound();
        }

        Response.Headers["Cache-Control"] = "no-cache";
        return File(stream, "application/javascript; charset=utf-8");
    }

    /// <summary>What the current user may do.</summary>
    /// <returns>Status.</returns>
    [HttpGet("Status")]
    public ActionResult GetStatus()
    {
        var config = Config;
        return Send(new
        {
            allowed = IsAllowed,
            isAdmin = IsAdmin,
            showButton = config.ShowButton,
            configured = !string.IsNullOrWhiteSpace(config.SlskdUrl)
                && !string.IsNullOrWhiteSpace(config.DownloadsPath)
                && !string.IsNullOrWhiteSpace(config.LibraryPath),
            user = UserName,
            version = typeof(Plugin).Assembly.GetName().Version?.ToString(),
        });
    }

    /// <summary>Starts a search.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The search id.</returns>
    [HttpPost("Search")]
    public async Task<ActionResult> StartSearch(CancellationToken ct)
    {
        if (!IsAllowed)
        {
            return Error("You don't have permission to use Jellyseek.", 403);
        }

        var body = await ReadBodyAsync(ct).ConfigureAwait(false);
        return await Run(async () =>
        {
            var session = await _manager.StartSearchAsync(Text(body, "query"), UserName, ct).ConfigureAwait(false);
            return Send(new { id = session.Id });
        }).ConfigureAwait(false);
    }

    /// <summary>Gets a search and, once finished, its results.</summary>
    /// <param name="id">Search id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The search.</returns>
    [HttpGet("Search/{id}")]
    public async Task<ActionResult> GetSearch([FromRoute] string id, CancellationToken ct)
    {
        if (!IsAllowed)
        {
            return Error("You don't have permission to use Jellyseek.", 403);
        }

        if (!Guid.TryParse(id, out var guid))
        {
            return Error("Unknown search.", 404);
        }

        var session = await _manager.GetSearchAsync(guid, UserName, IsAdmin, ct).ConfigureAwait(false);
        if (session == null)
        {
            return Error("That search has expired. Search again.", 404);
        }

        return Send(new
        {
            id = session.Id,
            query = session.Query,
            complete = session.Complete,
            responseCount = session.ResponseCount,
            error = session.Error,
            results = session.Complete ? session.Results : new System.Collections.Generic.List<SearchResult>(),
        });
    }

    /// <summary>Queues the whole album behind a search result.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The request.</returns>
    [HttpPost("Download")]
    public async Task<ActionResult> Download(CancellationToken ct)
    {
        if (!IsAllowed)
        {
            return Error("You don't have permission to use Jellyseek.", 403);
        }

        var body = await ReadBodyAsync(ct).ConfigureAwait(false);
        return await Run(async () =>
        {
            if (!Guid.TryParse(Text(body, "searchId"), out var searchId))
            {
                throw new JellyseekException("That search has expired. Search again.");
            }

            var request = await _manager.DownloadAsync(searchId, Text(body, "resultId"), UserName, IsAdmin, ct).ConfigureAwait(false);
            return Send(request);
        }).ConfigureAwait(false);
    }

    /// <summary>Lists download requests.</summary>
    /// <returns>Requests, newest first.</returns>
    [HttpGet("Requests")]
    public ActionResult GetRequests()
    {
        if (!IsAllowed)
        {
            return Error("You don't have permission to use Jellyseek.", 403);
        }

        return Send(_manager.GetRequests(UserName, IsAdmin));
    }

    /// <summary>Retries a request's failed files.</summary>
    /// <param name="id">Request id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>OK.</returns>
    [HttpPost("Requests/{id}/Retry")]
    public Task<ActionResult> Retry([FromRoute] string id, CancellationToken ct)
        => IsAllowed
            ? Run(async () => { await _manager.RetryAsync(id, UserName, IsAdmin, ct).ConfigureAwait(false); return Send(new { ok = true }); })
            : Task.FromResult<ActionResult>(Error("You don't have permission to use Jellyseek.", 403));

    /// <summary>Imports the files that finished, now.</summary>
    /// <param name="id">Request id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>OK.</returns>
    [HttpPost("Requests/{id}/Import")]
    public Task<ActionResult> Import([FromRoute] string id, CancellationToken ct)
        => IsAllowed
            ? Run(async () => { await _manager.ImportAnywayAsync(id, UserName, IsAdmin, ct).ConfigureAwait(false); return Send(new { ok = true }); })
            : Task.FromResult<ActionResult>(Error("You don't have permission to use Jellyseek.", 403));

    /// <summary>Cancels a request.</summary>
    /// <param name="id">Request id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>OK.</returns>
    [HttpPost("Requests/{id}/Cancel")]
    public Task<ActionResult> Cancel([FromRoute] string id, CancellationToken ct)
        => IsAllowed
            ? Run(async () => { await _manager.CancelAsync(id, UserName, IsAdmin, ct).ConfigureAwait(false); return Send(new { ok = true }); })
            : Task.FromResult<ActionResult>(Error("You don't have permission to use Jellyseek.", 403));

    /// <summary>Removes a finished request from the list.</summary>
    /// <param name="id">Request id.</param>
    /// <returns>OK.</returns>
    [HttpDelete("Requests/{id}")]
    public Task<ActionResult> Dismiss([FromRoute] string id)
        => IsAllowed
            ? Run(() => { _manager.Dismiss(id, UserName, IsAdmin); return Task.FromResult<ActionResult>(Send(new { ok = true })); })
            : Task.FromResult<ActionResult>(Error("You don't have permission to use Jellyseek.", 403));

    /// <summary>Gets the settings (admins only).</summary>
    /// <returns>Settings.</returns>
    [HttpGet("Config")]
    public ActionResult GetConfig()
    {
        if (!IsAdmin)
        {
            return Error("Only administrators can change Jellyseek's settings.", 403);
        }

        return Send(Config);
    }

    /// <summary>Saves the settings (admins only).</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The saved settings.</returns>
    [HttpPost("Config")]
    public async Task<ActionResult> SaveConfig(CancellationToken ct)
    {
        if (!IsAdmin)
        {
            return Error("Only administrators can change Jellyseek's settings.", 403);
        }

        var plugin = Plugin.Instance;
        if (plugin == null)
        {
            return Error("Jellyseek isn't loaded.", 500);
        }

        var body = await ReadBodyAsync(ct).ConfigureAwait(false);
        var c = plugin.Configuration;
        c.SlskdUrl = Text(body, "slskdUrl", c.SlskdUrl).Trim();
        c.SlskdApiKey = Text(body, "slskdApiKey", c.SlskdApiKey).Trim();
        c.DownloadsPath = Text(body, "downloadsPath", c.DownloadsPath).Trim();
        c.LibraryPath = Text(body, "libraryPath", c.LibraryPath).Trim();
        c.MinimumQuality = Text(body, "minimumQuality", c.MinimumQuality) switch
        {
            "lossless" => "lossless",
            "lossy256" => "lossy256",
            _ => "any"
        };
        c.OrganizeByTags = Flag(body, "organizeByTags", c.OrganizeByTags);
        c.AllowNonAdmins = Flag(body, "allowNonAdmins", c.AllowNonAdmins);
        c.ShowButton = Flag(body, "showButton", c.ShowButton);
        c.CleanUpTransfers = Flag(body, "cleanUpTransfers", c.CleanUpTransfers);
        c.SearchTimeoutSeconds = Math.Clamp(Number(body, "searchTimeoutSeconds", c.SearchTimeoutSeconds), 5, 120);
        c.MaxResults = Math.Clamp(Number(body, "maxResults", c.MaxResults), 5, 500);
        plugin.SaveConfiguration();
        return Send(c);
    }

    /// <summary>Checks the connection to slskd and the folders (admins only).</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One line per check.</returns>
    [HttpPost("Test")]
    public async Task<ActionResult> Test(CancellationToken ct)
    {
        if (!IsAdmin)
        {
            return Error("Only administrators can change Jellyseek's settings.", 403);
        }

        var checks = await _manager.TestAsync(ct).ConfigureAwait(false);
        return Send(checks.Select(c => new { name = c.Name, ok = c.Ok, detail = c.Detail }).ToList());
    }

    private static ContentResult Send(object value, int status = 200)
        => new()
        {
            Content = JsonSerializer.Serialize(value, value.GetType(), CamelCase),
            ContentType = "application/json; charset=utf-8",
            StatusCode = status,
        };

    private static ContentResult Error(string message, int status = 400) => Send(new { error = message }, status);

    private static string Text(JsonNode? body, string name, string fallback = "")
    {
        var node = body is JsonObject obj && obj.TryGetPropertyValue(name, out var value) ? value : null;
        if (node is JsonValue v && v.GetValueKind() == JsonValueKind.String)
        {
            return v.GetValue<string>();
        }

        return node == null ? fallback : node.ToJsonString().Trim('"');
    }

    private static bool Flag(JsonNode? body, string name, bool fallback)
    {
        var node = body is JsonObject obj && obj.TryGetPropertyValue(name, out var value) ? value : null;
        return node?.GetValueKind() switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => fallback
        };
    }

    private static int Number(JsonNode? body, string name, int fallback)
    {
        var node = body is JsonObject obj && obj.TryGetPropertyValue(name, out var value) ? value : null;
        if (node is JsonValue v)
        {
            if (v.GetValueKind() == JsonValueKind.Number && v.TryGetValue<int>(out var n))
            {
                return n;
            }

            if (v.GetValueKind() == JsonValueKind.String && int.TryParse(v.GetValue<string>(), out var parsed))
            {
                return parsed;
            }
        }

        return fallback;
    }

    private async Task<JsonNode?> ReadBodyAsync(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var text = await reader.ReadToEndAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<ActionResult> Run(Func<Task<ActionResult>> action)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (JellyseekException ex)
        {
            return Error(ex.Message);
        }
        catch (SlskdException ex)
        {
            return Error(ex.Message, 502);
        }
    }
}
