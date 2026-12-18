using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Jellyfin.Plugin.Jellyseek.Services;

/// <summary>Forgiving readers for slskd's JSON (property names are matched case-insensitively).</summary>
internal static class Json
{
    public static JsonNode? Prop(JsonNode? node, string name)
    {
        if (node is not JsonObject obj)
        {
            return null;
        }

        if (obj.TryGetPropertyValue(name, out var value))
        {
            return value;
        }

        foreach (var pair in obj)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return null;
    }

    public static string? Str(JsonNode? node, string name)
    {
        var v = Prop(node, name);
        if (v is not JsonValue value)
        {
            return null;
        }

        return value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>(),
            JsonValueKind.Number => value.ToJsonString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    public static long Long(JsonNode? node, string name)
    {
        var v = Prop(node, name);
        if (v is not JsonValue value)
        {
            return 0;
        }

        if (value.GetValueKind() == JsonValueKind.Number)
        {
            if (value.TryGetValue<long>(out var l))
            {
                return l;
            }

            if (value.TryGetValue<double>(out var d))
            {
                return (long)d;
            }
        }

        if (value.GetValueKind() == JsonValueKind.String
            && long.TryParse(value.GetValue<string>(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return 0;
    }

    public static double Double(JsonNode? node, string name)
    {
        var v = Prop(node, name);
        if (v is JsonValue value && value.GetValueKind() == JsonValueKind.Number && value.TryGetValue<double>(out var d))
        {
            return d;
        }

        return 0;
    }

    public static bool Bool(JsonNode? node, string name)
    {
        var v = Prop(node, name);
        return v is JsonValue value && value.GetValueKind() == JsonValueKind.True;
    }

    public static IEnumerable<JsonNode> Items(JsonNode? node)
    {
        if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                if (item != null)
                {
                    yield return item;
                }
            }
        }
    }

    /// <summary>Walks any JSON shape and returns every object that has the given properties.</summary>
    public static List<JsonObject> FindObjectsWith(JsonNode? root, params string[] names)
    {
        var found = new List<JsonObject>();
        var stack = new Stack<JsonNode>();
        if (root != null)
        {
            stack.Push(root);
        }

        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node is JsonObject obj)
            {
                var hasAll = true;
                foreach (var n in names)
                {
                    if (Prop(obj, n) == null)
                    {
                        hasAll = false;
                        break;
                    }
                }

                if (hasAll)
                {
                    found.Add(obj);
                }

                foreach (var pair in obj)
                {
                    if (pair.Value is JsonObject || pair.Value is JsonArray)
                    {
                        stack.Push(pair.Value);
                    }
                }
            }
            else if (node is JsonArray array)
            {
                foreach (var item in array)
                {
                    if (item is JsonObject || item is JsonArray)
                    {
                        stack.Push(item);
                    }
                }
            }
        }

        return found;
    }
}
