using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blazix.Cli.Registries;

/// <param name="Address">What add was given for it, as blazix.json's installed records it with the suffix.</param>
/// <param name="Stamp">Which version it is: the repository's commit, or a hash of the item's JSON.</param>
/// <param name="Suffix">What tells it from the other items of its address, when a URL's query, which the address leaves out, chose it.</param>
internal sealed record SharedAddition(string Address, string Stamp, SharedItem Item, string Suffix = "")
{
    /// <summary>The address without its branch, tag or commit.</summary>
    public string Key => Address.Split('#')[0] + Suffix;
}

/// <summary>
/// What add was asked for, with everything it depends on, from every registry: Blazix's own items by name, for
/// <see cref="Registry.Resolve"/>, and the others fetched, dependencies first.
/// </summary>
internal sealed class SharedPlan
{
    // Far more than a real item needs; it stops a registry that makes up dependencies without end.
    private const int MaxItems = 200;

    private readonly Dictionary<GitHubSource, GitHubRegistryFiles> _repositories = [];
    private readonly HashSet<string> _seen = [];
    private readonly RegistryNames _registries;

    private SharedPlan(RegistryNames registries) => _registries = registries;

    public List<string> BuiltIns { get; } = [];
    public List<SharedAddition> Items { get; } = [];

    /// <summary>Whether it's all files with a target of their own, which any folder can take.</summary>
    public bool IsUniversal => BuiltIns.Count == 0 && Items.Count > 0 && Items.TrueForAll(item => item.Item.IsUniversal);

    /// <summary>The settings of its bases, a later one's over the ones it depends on. Null without any.</summary>
    public SharedConfig? Config => Items.Select(item => item.Item.Config).OfType<SharedConfig>().Aggregate((SharedConfig?)null, (all, one) => all?.With(one) ?? one);

    /// <param name="names">What add was given.</param>
    /// <param name="directory">The folder a file's path is from.</param>
    /// <param name="registries">The registries the project names.</param>
    public static SharedPlan Load(IEnumerable<string> names, string directory, RegistryNames registries)
    {
        var plan = new SharedPlan(registries);
        foreach (var name in names)
        {
            plan.Visit(ItemAddress.Parse(name), directory, null);
        }
        return plan;
    }

    /// <summary>The items' JSON with their files' contents, as their registries have them, for view. Nothing they depend on.</summary>
    /// <param name="names">What view was given.</param>
    /// <param name="directory">The folder a file's path is from.</param>
    /// <param name="registries">The registries the project names.</param>
    /// <param name="builtIn">Makes the JSON of one of Blazix's own items, from its name.</param>
    public static List<JsonObject> Read(IEnumerable<string> names, string directory, RegistryNames registries, Func<string, JsonObject> builtIn)
    {
        var plan = new SharedPlan(registries);
        return [.. names.Select(ItemAddress.Parse).Select(address => address switch
        {
            ItemAddress.BuiltIn { Name: var name } => builtIn(name),
            ItemAddress.GitHub github => plan.ReadGitHub(github).Json,
            _ => ParseItem(address, plan.ReadText(address, directory, null)),
        })];
    }

    private string ReadText(ItemAddress address, string directory, ItemAddress? dependent)
    {
        switch (address)
        {
            case ItemAddress.Named named:
                return RegistryHttp.Get(_registries.Find(named.Registry, dependent).Item(named.Item, _registries.Style), "application/json");
            case ItemAddress.Url { Address: var url }:
                return RegistryHttp.Get(url, "application/json");
            default:
                var file = Path.GetFullPath(Path.Combine(directory, ((ItemAddress.LocalFile)address).Path));
                return File.Exists(file) ? File.ReadAllText(file) : throw new CliException($"there's no file {address}");
        }
    }

    private void Visit(ItemAddress address, string directory, ItemAddress? dependent)
    {
        if (address is ItemAddress.BuiltIn { Name: var name })
        {
            if (_seen.Add(name))
            {
                BuiltIns.Add(name);
            }
            return;
        }
        var file = address is ItemAddress.LocalFile { Path: var path } ? Path.GetFullPath(Path.Combine(directory, path)) : null;
        // A URL's query can choose the item, so it counts here.
        if (!_seen.Add(file ?? (address is ItemAddress.Url url ? url.Address.AbsoluteUri : address.ToString())))
        {
            return;
        }
        if (_seen.Count > MaxItems)
        {
            throw new CliException($"{dependent} depends on over {MaxItems} items, so blazix stopped");
        }
        if (file is not null && dependent is not (null or ItemAddress.LocalFile))
        {
            throw new CliException($"{dependent} depends on the file {Terminal.Clean(address.ToString())}, which is only on its author's machine. It needs a URL or owner/repo/item");
        }

        var (item, stamp) = address is ItemAddress.GitHub github ? FromGitHub(github) : FromJson(address, ReadText(address, directory, dependent));
        foreach (var dependency in item.RegistryDependencies)
        {
            Visit(ItemAddress.Parse(dependency), file is null ? directory : Path.GetDirectoryName(file)!, address);
        }
        // Not when the path names it, as in button.json?token=...
        var isChosenByQuery = address is ItemAddress.Url { Address: { Query.Length: > 1 } chosen } && !chosen.AbsolutePath.EndsWith($"/{item.Name}.json", StringComparison.Ordinal);
        Items.Add(new SharedAddition(address.ToString(), stamp, item, isChosenByQuery ? $" ({item.Name})" : ""));
    }

    private (SharedItem Item, string Stamp) FromGitHub(ItemAddress.GitHub address)
    {
        var (_, item, files) = ReadGitHub(address);
        return (item, files.Commit ?? address.Source.Ref ?? "HEAD");
    }

    private (JsonObject Json, SharedItem Item, GitHubRegistryFiles Files) ReadGitHub(ItemAddress.GitHub address)
    {
        if (!_repositories.TryGetValue(address.Source, out var files))
        {
            files = _repositories[address.Source] = new GitHubRegistryFiles(address.Source);
        }
        if (files.Read("registry.json") is null)
        {
            throw new CliException($"{address.Source} has no registry.json at its root, so it isn't a registry");
        }
        var source = RegistrySource.Load(files, address.Item);
        var entry = source.Items.Find(e => e.Name == address.Item);
        // Another item's problem doesn't stop this one.
        var problems = source.Problems.Where(p => p.Item is null || p.Item == address.Item).ToList();
        if (entry is null && problems.Count == 0)
        {
            throw new CliException($"{address.Source} has no item '{Terminal.Clean(address.Item)}'");
        }
        RefuseReact(address, entry?.Json);
        return problems.Count == 0 && entry?.Item is { } item ? (entry.Json, item, files) : throw Broken(address, problems);
    }

    private static JsonObject ParseItem(ItemAddress address, string text)
    {
        JsonObject? json;
        try
        {
            json = SharedItem.Parse(text) as JsonObject;
        }
        catch (JsonException ex)
        {
            throw new CliException($"{address} isn't a registry item: it isn't JSON blazix can read ({Terminal.Clean(ex.Message)})");
        }
        if (json is null || (json["name"] is null && json["type"] is null))
        {
            throw new CliException($"{address} isn't a registry item");
        }
        if (json["items"] is JsonArray || json["include"] is JsonArray)
        {
            throw new CliException($"{address} is a whole registry. Add one of its items, whose files 'blazix build' writes beside it: {Suggest(address)}");
        }
        RefuseReact(address, json);
        return json;
    }

    private static (SharedItem Item, string Stamp) FromJson(ItemAddress address, string text)
    {
        var json = ParseItem(address, text);
        var problems = new List<Problem>();
        var item = SharedItem.Read(json, null, authoring: false, (message, fix) => problems.Add(new Problem(address.ToString(), null, message, fix)));
        if (item?.Files.FirstOrDefault(file => file.Content is null) is { } empty)
        {
            throw new CliException($"{address} has no content for {Terminal.Clean(empty.Path)}: it's an item's source. 'blazix build' makes the file to add");
        }
        var stamp = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
        return item is not null && problems.Count == 0 ? (item, stamp) : throw Broken(address, problems);
    }

    private static string Suggest(ItemAddress address) => address.ToString().Replace("registry.json", "<item>.json", StringComparison.Ordinal);

    /// <summary>An item of a React registry, shadcn's own and most others: said plainly, since the format is the same.</summary>
    private static void RefuseReact(ItemAddress address, JsonObject? json)
    {
        var paths = (json?["files"] as JsonArray ?? []).OfType<JsonObject>().Select(file => file["path"]).Where(p => p?.GetValueKind() == JsonValueKind.String).Select(p => (string)p!);
        var npm = json?["dependencies"] is JsonArray { Count: > 0 } && json["$schema"]?.ToString().Contains("ui.shadcn.com", StringComparison.Ordinal) == true;
        if (npm || paths.Any(p => Path.GetExtension(p) is ".tsx" or ".jsx" or ".vue" or ".svelte"))
        {
            throw new CliException($"{address} is for React or another JavaScript framework, not Blazor");
        }
    }

    private static CliException Broken(ItemAddress address, List<Problem> problems) =>
        new($"{address} can't be added:\n{string.Join('\n', problems.Select(p => $"  - {Terminal.Clean(p.Message)}"))}");
}
