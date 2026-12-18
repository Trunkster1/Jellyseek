using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Jellyseek.Configuration;

namespace Jellyfin.Plugin.Jellyseek.Services;

/// <summary>Raised when slskd returns an error or can't be reached.</summary>
public class SlskdException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="SlskdException"/> class.</summary>
    /// <param name="message">Message.</param>
    /// <param name="inner">Inner exception.</param>
    public SlskdException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

/// <summary>
/// Minimal client for the slskd v0 HTTP API.
/// </summary>
public class SlskdClient
{
    private readonly IHttpClientFactory _httpClientFactory;

    /// <summary>Initializes a new instance of the <see cref="SlskdClient"/> class.</summary>
    /// <param name="httpClientFactory">HTTP client factory.</param>
    public SlskdClient(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    private static PluginConfiguration Config =>
        Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>Checks that slskd is reachable and the key works.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>slskd's application info.</returns>
    public Task<JsonNode?> GetApplicationAsync(CancellationToken ct)
        => SendAsync(HttpMethod.Get, "application", null, ct);

    /// <summary>Starts a search.</summary>
    /// <param name="id">Search id (a new GUID).</param>
    /// <param name="text">Search text.</param>
    /// <param name="timeoutMs">Search timeout in ms.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task StartSearchAsync(Guid id, string text, int timeoutMs, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["id"] = id.ToString(),
            ["searchText"] = text,
            ["searchTimeout"] = timeoutMs,
            ["responseLimit"] = 250,
            ["fileLimit"] = 20000,
            ["filterResponses"] = true,
            ["minimumResponseFileCount"] = 1,
        };
        return SendAsync(HttpMethod.Post, "searches", body, ct);
    }

    /// <summary>Gets a search's state.</summary>
    /// <param name="id">Search id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The search state.</returns>
    public Task<JsonNode?> GetSearchAsync(Guid id, CancellationToken ct)
        => SendAsync(HttpMethod.Get, "searches/" + id, null, ct);

    /// <summary>Gets a finished search's responses.</summary>
    /// <param name="id">Search id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The responses.</returns>
    public Task<JsonNode?> GetSearchResponsesAsync(Guid id, CancellationToken ct)
        => SendAsync(HttpMethod.Get, "searches/" + id + "/responses", null, ct);

    /// <summary>Deletes a search.</summary>
    /// <param name="id">Search id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task DeleteSearchAsync(Guid id, CancellationToken ct)
        => SendAsync(HttpMethod.Delete, "searches/" + id, null, ct);

    /// <summary>Lists one of a user's shared folders (and usually its subfolders).</summary>
    /// <param name="username">Soulseek username.</param>
    /// <param name="directory">Remote folder path.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The folder listing.</returns>
    public Task<JsonNode?> GetDirectoryAsync(string username, string directory, CancellationToken ct)
        => SendAsync(
            HttpMethod.Post,
            "users/" + Uri.EscapeDataString(username) + "/directory",
            new JsonObject { ["directory"] = directory },
            ct);

    /// <summary>Queues downloads from a user.</summary>
    /// <param name="username">Soulseek username.</param>
    /// <param name="files">Array of { filename, size }.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task EnqueueAsync(string username, JsonArray files, CancellationToken ct)
        => SendAsync(HttpMethod.Post, "transfers/downloads/" + Uri.EscapeDataString(username), files, ct);

    /// <summary>Gets the download transfers for one user.</summary>
    /// <param name="username">Soulseek username.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transfers, or null if there are none.</returns>
    public Task<JsonNode?> GetDownloadsAsync(string username, CancellationToken ct)
        => SendAsync(HttpMethod.Get, "transfers/downloads/" + Uri.EscapeDataString(username), null, ct, allowNotFound: true);

    /// <summary>Cancels (and optionally removes) a download.</summary>
    /// <param name="username">Soulseek username.</param>
    /// <param name="transferId">Transfer id.</param>
    /// <param name="remove">Also remove it from the list.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task CancelDownloadAsync(string username, string transferId, bool remove, CancellationToken ct)
        => SendAsync(
            HttpMethod.Delete,
            "transfers/downloads/" + Uri.EscapeDataString(username) + "/" + Uri.EscapeDataString(transferId)
                + (remove ? "?remove=true" : string.Empty),
            null,
            ct,
            allowNotFound: true);

    private async Task<JsonNode?> SendAsync(
        HttpMethod method,
        string path,
        JsonNode? body,
        CancellationToken ct,
        bool allowNotFound = false)
    {
        var config = Config;
        if (string.IsNullOrWhiteSpace(config.SlskdUrl))
        {
            throw new SlskdException("The slskd URL isn't set. Add it in Jellyseek's settings.");
        }

        var url = config.SlskdUrl.Trim().TrimEnd('/') + "/api/v0/" + path;
        using var request = new HttpRequestMessage(method, url);
        if (!string.IsNullOrWhiteSpace(config.SlskdApiKey))
        {
            request.Headers.TryAddWithoutValidation("X-API-Key", config.SlskdApiKey.Trim());
        }

        if (body != null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        }

        var client = _httpClientFactory.CreateClient("Jellyseek");
        HttpResponseMessage response;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            response = await client.SendAsync(request, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
        {
            if (ct.IsCancellationRequested)
            {
                throw;
            }

            throw new SlskdException("Couldn't reach slskd at " + config.SlskdUrl + ": " + ex.Message, ex);
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new SlskdException(
                    "slskd refused the API key (" + (int)response.StatusCode + "). Check the key and that its role is readwrite.");
            }

            if (!response.IsSuccessStatusCode)
            {
                var snippet = text.Length > 300 ? text.Substring(0, 300) : text;
                throw new SlskdException("slskd returned " + (int)response.StatusCode + ": " + snippet);
            }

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
    }
}
