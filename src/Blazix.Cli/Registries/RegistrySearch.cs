using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blazix.Cli.Registries;

/// <param name="Text">Words to find in an item's name, title or description. All of them have to match. Null for every item.</param>
/// <param name="Types">The types of items, with or without <c>registry:</c>; empty for every type.</param>
/// <param name="Limit">How many items to return.</param>
/// <param name="Offset">How many to skip first.</param>
internal sealed record SearchQuery(string? Text = null, IReadOnlyList<string>? Types = null, int Limit = 100, int Offset = 0);

/// <param name="Registry">The registry it's in: <c>@acme</c>, <c>acme/ui</c> or a URL.</param>
/// <param name="Address">What to give add for it.</param>
internal sealed record FoundItem(string Name, string? Title, string? Type, string? Description, string Registry, string Address);

/// <param name="Total">How many items match, in every page.</param>
/// <param name="Skipped">The registries that couldn't be read, and why.</param>
internal sealed record SearchResults(IReadOnlyList<FoundItem> Items, int Total, int Offset, int Limit, bool HasMore, IReadOnlyList<(string Registry, string Message)> Skipped);

/// <summary>
/// shadcn's search: the items of registries, whose lists it reads. A registry can search on its server instead (shadcn's
/// dynamic search): it gets the query, and answers with one page and <c>pagination</c>. Nothing here prints.
/// </summary>
internal static class RegistrySearch
{
    private const string TypePrefix = "registry:";

    /// <summary>One registry's items. <paramref name="Page"/> is null when they're all of them, for the CLI to search.</summary>
    private sealed record Catalog(List<FoundItem> Items, Pagination? Page);

    private sealed record Pagination(int Total, int Offset, int Limit, bool HasMore);

    /// <summary>What a search is of when it names no registry: Blazix's own, then the ones blazix.json names.</summary>
    public static IReadOnlyList<string> Registries(RegistryNames names) => [NamedRegistry.BuiltIn, .. names.All.Select(registry => registry.Name)];

    /// <param name="registries">Names (<c>@acme</c>), GitHub repositories (<c>acme/ui#v1</c>) and URLs of registry.json files.</param>
    /// <param name="query">What to find.</param>
    /// <param name="names">The registries the project names.</param>
    /// <param name="skipFailures">Whether one that can't be read is left out, in <see cref="SearchResults.Skipped"/>, rather than an error.</param>
    public static SearchResults Search(IReadOnlyList<string> registries, SearchQuery query, RegistryNames names, bool skipFailures = false)
    {
        var types = (query.Types ?? []).Select(Type).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (types.Where(type => !SharedItem.Types.Contains(type, StringComparer.OrdinalIgnoreCase)).ToList() is { Count: > 0 } unknown)
        {
            throw new CliException($"there's no type {string.Join(", ", unknown.Select(type => Terminal.Clean(ShortType(type))))}. Use {string.Join(", ", SharedItem.Types.Select(ShortType))}");
        }
        if (query.Limit < 1 || query.Offset < 0)
        {
            throw new CliException("the limit has to be 1 or more, and the offset 0 or more");
        }
        // Of several, each gives its first items, up to the end of the page, to cut the page from.
        var asked = registries.Count == 1 ? query : query with { Limit = (int)Math.Min((long)query.Offset + query.Limit, int.MaxValue), Offset = 0 };
        var (catalogs, skipped) = ReadAll(registries, asked with { Types = [.. types] }, names, skipFailures);

        if (catalogs is [{ Page: { } page, Items: var only }])
        {
            return new SearchResults(only, page.Total, page.Offset, page.Limit, page.HasMore, skipped);
        }
        var words = Words(query.Text);
        var matches = catalogs.Where(catalog => catalog.Page is null).SelectMany(catalog => catalog.Items)
            .Where(item => types.Count == 0 || (item.Type is { } type && types.Contains(Type(type))))
            .Select(item => (Item: item, Rank: Rank(item, query.Text, words)))
            .Where(match => match.Rank is not null)
            .OrderBy(match => match.Rank)
            .Select(match => match.Item)
            .ToList();
        var paged = catalogs.Where(catalog => catalog.Page is not null).ToList();
        var total = matches.Count + paged.Sum(catalog => catalog.Page!.Total);
        List<FoundItem> items = [.. matches.Concat(paged.SelectMany(catalog => catalog.Items)).Skip(query.Offset).Take(query.Limit)];
        return new SearchResults(items, total, query.Offset, query.Limit, items.Count > 0 && (long)query.Offset + items.Count < total, skipped);
    }

    private static (List<Catalog> Catalogs, List<(string Registry, string Message)> Skipped) ReadAll(IReadOnlyList<string> registries, SearchQuery query, RegistryNames names, bool skipFailures)
    {
        var results = new Catalog?[registries.Count];
        var errors = new CliException?[registries.Count];
        Parallel.For(0, registries.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            try
            {
                results[i] = Read(registries[i], query, names);
            }
            catch (CliException ex)
            {
                errors[i] = ex;
            }
        });
        if (!skipFailures && Array.Find(errors, error => error is not null) is { } first)
        {
            throw new CliException(first.Message);
        }
        return ([.. results.OfType<Catalog>()], [.. registries.Zip(errors).Where(pair => pair.Second is not null).Select(pair => (pair.First, pair.Second!.Message))]);
    }

    private static Catalog Read(string registry, SearchQuery query, RegistryNames names)
    {
        if (registry == NamedRegistry.BuiltIn)
        {
            return new Catalog([.. Registry.All().Select(item => new FoundItem(item.Name, null, item.Type, item.Description, registry, item.Name))], null);
        }
        if (registry.StartsWith('@') && NamedRegistry.IsName(registry))
        {
            // shadcn's convention: a named registry's list is where an item called registry would be.
            return ReadList(registry, names.Find(registry).Item("registry", names.Style), query, name => $"{registry}/{name}");
        }
        if (registry.Contains("://", StringComparison.Ordinal) && ItemAddress.Parse(registry) is ItemAddress.Url url)
        {
            return ReadList(url.ToString(), RegistryRequest.For(url.Address), query, ItemBeside(url));
        }
        if (GitHubSource.Parse(registry) is { } github)
        {
            var reference = github.Ref is null ? "" : "#" + github.Ref;
            return new Catalog(ReadItems(RegistrySource.List(new GitHubRegistryFiles(github)), registry, name => $"{github.Owner}/{github.Repo}/{name}{reference}"), null);
        }
        throw new CliException($"'{Terminal.Clean(registry)}' isn't a registry. Give a name such as @acme, a GitHub repository (acme/ui), or the URL of a registry.json. "
            + "To search for text, use --query");
    }

    /// <summary>The URL of an item of the registry.json at this one: the files are side by side.</summary>
    private static Func<string, string> ItemBeside(ItemAddress.Url list)
    {
        var url = list.Address.OriginalString;
        var end = url.IndexOf('?') is >= 0 and var query ? query : url.Length;
        const string file = "/registry.json";
        return url[..end].EndsWith(file, StringComparison.Ordinal)
            ? name => $"{url[..(end - file.Length)]}/{name}.json{url[end..]}"
            : throw new CliException($"{list} isn't a registry's list. Its URL ends in /registry.json");
    }

    private static Catalog ReadList(string registry, RegistryRequest request, SearchQuery query, Func<string, string> address)
    {
        var text = RegistryHttp.Get(request with { Url = WithQuery(request.Url, query) }, "application/json");
        JsonObject? json;
        try
        {
            json = JsonNode.Parse(text) as JsonObject;
            // A key given twice throws only once the object is read.
            _ = json?.Count;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            throw new CliException($"{registry}'s registry.json isn't JSON");
        }
        if (json?["items"] is not JsonArray list)
        {
            throw new CliException(json?["include"] is JsonArray
                ? $"{registry}'s registry.json is its source. 'blazix build' makes the one to search"
                : $"{registry}'s registry.json has no items");
        }
        var items = ReadItems(list.OfType<JsonObject>(), registry, address);
        var page = json["pagination"] is JsonObject pagination
            ? new Pagination(Number(pagination, "total", items.Count), Number(pagination, "offset", query.Offset), Number(pagination, "limit", query.Limit), Flag(pagination, "hasMore"))
            : null;
        return new Catalog(items, page);
    }

    /// <summary>The parameters of shadcn's dynamic search, which a static host ignores.</summary>
    private static Uri WithQuery(Uri url, SearchQuery query)
    {
        var values = new List<string>();
        if (!string.IsNullOrWhiteSpace(query.Text))
        {
            values.Add("q=" + Uri.EscapeDataString(query.Text.Trim()));
        }
        if (query.Types is { Count: > 0 } types)
        {
            values.Add("type=" + Uri.EscapeDataString(string.Join(',', types)));
        }
        values.Add($"limit={query.Limit}");
        values.Add($"offset={query.Offset}");
        var own = url.Query.TrimStart('?');
        return new UriBuilder(url) { Query = string.Join('&', own.Length == 0 ? values : [own, .. values]) }.Uri;
    }

    // An item whose name add couldn't take is left out: its address would be a wrong one.
    private static List<FoundItem> ReadItems(IEnumerable<JsonObject> items, string registry, Func<string, string> address) =>
    [
        .. from item in items
           let name = Text(item, "name")
           where name is not null && SharedItem.IsName(name)
           select new FoundItem(name, Text(item, "title"), Text(item, "type"), Text(item, "description"), registry, address(name)),
    ];

    public static string ShortType(string type) => type.StartsWith(TypePrefix, StringComparison.OrdinalIgnoreCase) ? type[TypePrefix.Length..] : type;

    private static string Type(string type) => TypePrefix + ShortType(type);

    private static string[] Words(string? text) => (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>How well the item matches, 0 the best, or null when a word isn't in it. The name counts most, then the title.</summary>
    private static int? Rank(FoundItem item, string? text, string[] words)
    {
        if (words.Length == 0 || Joined(item.Name) == Joined(text!))
        {
            return 0;
        }
        var ranks = words.Select(word => Rank(item, word)).ToList();
        return ranks.Contains(null) ? null : ranks.Sum();
    }

    private static int? Rank(FoundItem item, string word)
    {
        // date-field is found by datefield too.
        var (name, joined) = (Joined(item.Name), Joined(word));
        if (joined.Length > 0 && name.Contains(joined, StringComparison.Ordinal))
        {
            return name.StartsWith(joined, StringComparison.Ordinal) ? 1 : 2;
        }
        if (item.Title?.Contains(word, StringComparison.OrdinalIgnoreCase) == true)
        {
            return 3;
        }
        return item.Description?.Contains(word, StringComparison.OrdinalIgnoreCase) == true ? 4 : null;
    }

    private static string Joined(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private static string? Text(JsonObject json, string key) => json[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static int Number(JsonObject json, string key, int otherwise) => json[key] is JsonValue value && value.TryGetValue<int>(out var number) && number >= 0 ? number : otherwise;

    private static bool Flag(JsonObject json, string key) => json[key] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;
}
