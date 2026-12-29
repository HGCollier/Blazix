using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blazix.Cli.Registries;

/// <summary>
/// The public list of registries, as shadcn's: their names work in any project, without registry add. Someone else's URLs, so
/// one that isn't right is as good as not there.
/// </summary>
internal static class RegistryDirectory
{
    private const string Source = "https://blazix-ui.com/r/registries.json";

    public const string Page = "https://blazix-ui.com/docs/registry/directory";

    /// <summary>The registries on the list, of these names. It's read once for them all.</summary>
    public static IReadOnlyList<NamedRegistry> Find(IReadOnlyCollection<string> names)
    {
        JsonNode? list;
        try
        {
            list = SharedItem.Parse(RegistryHttp.Get(new Uri(Source), "application/json"));
        }
        catch (JsonException)
        {
            throw new CliException($"{Source} isn't a list of registries");
        }
        return [.. (list as JsonArray ?? []).OfType<JsonObject>().Select(Read).OfType<NamedRegistry>().Where(registry => names.Contains(registry.Name)).DistinctBy(registry => registry.Name)];
    }

    private static NamedRegistry? Read(JsonObject entry)
    {
        if (entry["name"] is not JsonValue nameValue || !nameValue.TryGetValue<string>(out var name)
            || entry["url"] is not JsonValue urlValue || !urlValue.TryGetValue<string>(out var url))
        {
            return null;
        }
        // No ${VARIABLE}: the list could then have the CLI send what's in this computer's environment to someone.
        var isRight = NamedRegistry.IsName(name) && name != NamedRegistry.BuiltIn && NamedRegistry.Problem(url) is null
            && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !url.Contains("${", StringComparison.Ordinal);
        return isRight ? new NamedRegistry(name, url) : null;
    }
}
