using System;
using System.Reflection;

namespace Jellyfin.Plugin.Jellyseek.Services;

/// <summary>
/// Reads artist and album tags with the TagLibSharp library the Jellyfin server already ships.
/// Uses reflection so the plugin has no dependency of its own; returns nothing if it isn't available.
/// </summary>
internal static class TagReader
{
    private static readonly Lazy<MethodInfo?> CreateMethod = new(FindCreate);

    public static (string? Artist, string? Album) Read(string path)
    {
        try
        {
            var create = CreateMethod.Value;
            if (create == null)
            {
                return (null, null);
            }

            using var file = create.Invoke(null, new object[] { path }) as IDisposable;
            if (file == null)
            {
                return (null, null);
            }

            var tag = file.GetType().GetProperty("Tag")?.GetValue(file);
            if (tag == null)
            {
                return (null, null);
            }

            var artist = Text(tag, "FirstAlbumArtist") ?? Text(tag, "FirstPerformer");
            var album = Text(tag, "Album");
            return (artist, album);
        }
        catch (Exception)
        {
            return (null, null);
        }
    }

    private static string? Text(object tag, string property)
    {
        var value = tag.GetType().GetProperty(property)?.GetValue(tag) as string;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static MethodInfo? FindCreate()
    {
        try
        {
            Type? type = null;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = assembly.GetType("TagLib.File", false);
                if (type != null)
                {
                    break;
                }
            }

            type ??= Type.GetType("TagLib.File, TagLibSharp", false);
            return type?.GetMethod(
                "Create",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(string) },
                null);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
