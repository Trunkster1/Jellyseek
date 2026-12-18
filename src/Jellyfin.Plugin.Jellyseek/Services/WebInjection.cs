using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Jellyseek.Services;

/// <summary>
/// Adds Jellyseek's script to the web client's index.html through the optional File Transformation plugin,
/// which puts a Jellyseek button in the web interface. Without that plugin, Jellyseek is still available
/// from the dashboard.
/// </summary>
public class WebInjection : IHostedService
{
    private const string ScriptTag = "<script defer src=\"../Jellyseek/ClientScript\"></script>";
    private readonly ILogger<WebInjection> _logger;

    /// <summary>Initializes a new instance of the <see cref="WebInjection"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public WebInjection(ILogger<WebInjection> logger)
    {
        _logger = logger;
    }

    /// <summary>File Transformation callback: adds the script tag to index.html.</summary>
    /// <param name="payload">Payload from File Transformation, holding the file's "contents".</param>
    /// <returns>The changed contents.</returns>
    public static string TransformIndex(object payload)
    {
        var contents = ReadContents(payload)
            ?? throw new InvalidOperationException("Jellyseek couldn't read index.html from File Transformation.");

        if (contents.Contains("Jellyseek/ClientScript", StringComparison.Ordinal))
        {
            return contents;
        }

        // Only ever touch an HTML page; anything else is returned unchanged.
        var end = contents.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        return end >= 0 ? contents.Insert(end, ScriptTag) : contents;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            Register();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Jellyseek: couldn't register with File Transformation; use Jellyseek from the dashboard instead");
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private void Register()
    {
        var assembly = AssemblyLoadContext.All
            .SelectMany(context => context.Assemblies)
            .FirstOrDefault(a => a.FullName?.Contains(".FileTransformation", StringComparison.Ordinal) ?? false);
        var method = assembly?
            .GetType("Jellyfin.Plugin.FileTransformation.PluginInterface")?
            .GetMethod("RegisterTransformation", BindingFlags.Public | BindingFlags.Static);

        if (method == null)
        {
            _logger.LogInformation(
                "Jellyseek: File Transformation plugin not found, so there's no Jellyseek button in the web interface. "
                + "Jellyseek is still available from the dashboard.");
            return;
        }

        var json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["id"] = Plugin.PluginGuid,
            // File Transformation groups transformations by this exact text and, for each file, runs only
            // the group whose text equals the file name, falling back to regex matching only when there is
            // none. Other plugins register "index.html", so it must be exactly that to join their group.
            // As a regex it also matches script chunks like "...index-html....js"; TransformIndex leaves any
            // file without </body> untouched, so those are safe.
            ["fileNamePattern"] = "index.html",
            ["callbackAssembly"] = typeof(WebInjection).Assembly.FullName ?? string.Empty,
            ["callbackClass"] = typeof(WebInjection).FullName ?? string.Empty,
            ["callbackMethod"] = nameof(TransformIndex),
        });

        // Build the payload in whatever type File Transformation expects (normally a Newtonsoft JObject),
        // without this plugin referencing Newtonsoft itself.
        var parameterType = method.GetParameters().FirstOrDefault()?.ParameterType ?? typeof(object);
        object? payload;
        var parse = parameterType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
        if (parse != null && parse.ReturnType != typeof(void))
        {
            payload = parse.Invoke(null, new object[] { json });
        }
        else if (parameterType == typeof(string))
        {
            payload = json;
        }
        else
        {
            payload = JsonSerializer.Deserialize(json, parameterType);
        }

        method.Invoke(null, new[] { payload });
        _logger.LogInformation("Jellyseek: added the Jellyseek button to the web interface (via File Transformation)");
    }

    private static string? ReadContents(object? payload)
    {
        switch (payload)
        {
            case null:
                return null;
            case string text:
                return text;
            case JsonElement element:
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, "contents", StringComparison.OrdinalIgnoreCase))
                    {
                        return property.Value.GetString();
                    }
                }

                return null;
        }

        var type = payload.GetType();

        // A plain object with a Contents property.
        var prop = type.GetProperty("Contents", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
        if (prop != null && prop.GetIndexParameters().Length == 0)
        {
            return prop.GetValue(payload)?.ToString();
        }

        // A JObject: use its string indexer.
        var indexer = type.GetProperties()
            .FirstOrDefault(p =>
            {
                var parameters = p.GetIndexParameters();
                return parameters.Length == 1 && parameters[0].ParameterType == typeof(string);
            });
        return indexer?.GetValue(payload, new object[] { "contents" })?.ToString();
    }
}
