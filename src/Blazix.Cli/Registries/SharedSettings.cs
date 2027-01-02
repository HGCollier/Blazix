using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blazix.Cli.Registries;

/// <summary>
/// An item's envVars, as .NET configuration: appsettings.Development.json, since .NET doesn't read .env. A key's sections are
/// split by a colon, or by two underscores as in an environment variable: Smtp:Host.
/// </summary>
internal static class SharedSettings
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The settings with the values that weren't there, and their names. Null when the file isn't plain JSON, such as one with comments: writing it back would lose them.</summary>
    public static (string Json, List<string> Added)? Add(string? settings, Dictionary<string, string> values)
    {
        JsonObject root;
        try
        {
            root = string.IsNullOrWhiteSpace(settings) ? [] : JsonNode.Parse(settings) as JsonObject ?? throw new JsonException();
        }
        catch (JsonException)
        {
            return null;
        }
        var added = new List<string>();
        foreach (var (key, value) in values)
        {
            var path = key.Replace("__", ":", StringComparison.Ordinal);
            if (!Has(root, path) && TryAdd(root, path.Split(':'), value))
            {
                added.Add(key);
            }
        }
        return (root.ToJsonString(Indented) + "\n", added);
    }

    // A key can hold a whole path, "Smtp:Host", which .NET takes for the same as a Host in Smtp, and doesn't start with both.
    private static bool Has(JsonObject section, string path) => section.Any(entry =>
        string.Equals(entry.Key, path, StringComparison.OrdinalIgnoreCase)
        || (entry.Value is JsonObject inner && path.StartsWith(entry.Key + ":", StringComparison.OrdinalIgnoreCase) && Has(inner, path[(entry.Key.Length + 1)..])));

    private static bool TryAdd(JsonObject section, string[] path, string value)
    {
        foreach (var name in path[..^1])
        {
            // Configuration's keys don't mind the case.
            var key = Find(section, name) ?? name;
            section[key] ??= new JsonObject();
            if (section[key] is not JsonObject inner)
            {
                return false;
            }
            section = inner;
        }
        section[path[^1]] = value;
        return true;
    }

    private static string? Find(JsonObject section, string name) =>
        section.Select(entry => entry.Key).FirstOrDefault(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase));
}
