using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Blazix.Cli.Registries;

/// <summary>The files of a registry's source: a folder, or a GitHub repository. Paths are from its root, with forward slashes.</summary>
internal abstract class RegistryFiles
{
    private readonly Dictionary<string, string?> _read = [];

    /// <summary>What messages call a file of it.</summary>
    public abstract string Name(string path);

    protected abstract string? ReadFile(string path);

    /// <summary>The file's text, or null when there's no such file. Read once.</summary>
    public string? Read(string path)
    {
        lock (_read)
        {
            if (_read.TryGetValue(path, out var known))
            {
                return known;
            }
        }
        var text = ReadFile(path);
        lock (_read)
        {
            _read[path] = text;
        }
        return text;
    }
}

internal sealed class LocalRegistryFiles(string root) : RegistryFiles
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public override string Name(string path) => path;

    protected override string? ReadFile(string path)
    {
        var full = Path.Combine(root, path);
        try
        {
            return File.Exists(full) ? StrictUtf8.GetString(File.ReadAllBytes(full)).TrimStart('\uFEFF') : null;
        }
        catch (DecoderFallbackException)
        {
            throw new CliException($"{path} isn't text (UTF-8), which is all a registry can hold");
        }
    }
}

internal sealed class GitHubRegistryFiles : RegistryFiles
{
    private readonly GitHubSource _source;
    private readonly string _at;

    public GitHubRegistryFiles(GitHubSource source)
    {
        _source = source;
        Commit = FindCommit(source);
        _at = Commit ?? source.Ref ?? "HEAD";
    }

    /// <summary>The commit it's read at. Null when GitHub's API wouldn't say: without signing in, it answers 60 requests an hour.</summary>
    public string? Commit { get; }

    public override string Name(string path) => $"{_source}: {path}";

    // Every file from one commit, so a push halfway through can't mix two versions of an item.
    private static string? FindCommit(GitHubSource source)
    {
        var reference = string.Join('/', (source.Ref ?? "HEAD").Split('/').Select(Uri.EscapeDataString));
        try
        {
            var sha = RegistryHttp.Get(new Uri($"https://api.github.com/repos/{source.Owner}/{source.Repo}/commits/{reference}"), "application/vnd.github.sha").Trim();
            return sha.Length == 40 && sha.All(char.IsAsciiHexDigit) ? sha : null;
        }
        catch (RegistryHttpException ex) when (ex.Status is HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity)
        {
            throw new CliException($"couldn't find {source} on GitHub: check the owner{(source.Ref is null ? " and the repository" : ", the repository, and the branch, tag or commit")}. Private repositories don't work yet");
        }
        catch (RegistryHttpException)
        {
            return null;
        }
    }

    protected override string? ReadFile(string path)
    {
        var url = string.Join('/', _at.Split('/').Concat(path.Split('/')).Select(Uri.EscapeDataString));
        try
        {
            return RegistryHttp.Get(new Uri($"https://raw.githubusercontent.com/{_source.Owner}/{_source.Repo}/{url}"), "text/plain, */*");
        }
        catch (RegistryHttpException ex) when (ex.Status == HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}

/// <summary>
/// A registry read from its source: the root registry.json, the ones it includes, and every item they list. It finds every
/// problem rather than stopping at the first, for <c>registry validate</c>.
/// </summary>
internal sealed class RegistrySource
{
    private const string FileName = "registry.json";
    private const int MaxIncludes = 32;

    /// <param name="Item">The item, with its files' contents.</param>
    /// <param name="Json">The item's JSON, its paths from the registry's root, as build writes it.</param>
    public sealed record Entry(string Name, SharedItem? Item, JsonObject Json);

    private static readonly string[] RootKeys = ["name", "homepage"];

    private readonly RegistryFiles _files;
    private readonly bool _authoring;
    private bool _listing;
    private readonly Dictionary<string, string> _includedFrom = [];
    private readonly Dictionary<string, string> _names = [];

    private RegistrySource(RegistryFiles files, bool authoring) => (_files, _authoring) = (files, authoring);

    public List<Problem> Problems { get; } = [];
    public List<Entry> Items { get; } = [];
    public List<string> RegistryFiles { get; } = [];

    /// <summary>The root registry.json's own fields: name, homepage...</summary>
    public JsonObject Root { get; private set; } = [];

    /// <param name="files">The registry's files.</param>
    /// <param name="only">The one item to read the files of, when it isn't every item.</param>
    /// <param name="authoring">Whether to report what add would ignore.</param>
    public static RegistrySource Load(RegistryFiles files, string? only = null, bool authoring = false)
    {
        var source = new RegistrySource(files, authoring);
        source.LoadFile(FileName, [], null, only);
        return source;
    }

    /// <summary>The registry's items as they're listed, without reading their files: from GitHub, each is a request.</summary>
    public static IReadOnlyList<JsonObject> List(RegistryFiles files)
    {
        var source = new RegistrySource(files, authoring: false) { _listing = true };
        source.LoadFile(FileName, [], null, null);
        // An item's problem is for add to report.
        return source.Problems.Find(problem => problem.Item is null) is { } problem
            ? throw new CliException(Terminal.Clean($"{problem.File}: {problem.Message}"))
            : [.. source.Items.Select(item => item.Json)];
    }

    private void LoadFile(string path, List<string> chain, string? inherited, string? only)
    {
        var name = _files.Name(path);
        var includer = chain.Count == 0 ? name : chain[^1];
        if (chain.Contains(name))
        {
            Problems.Add(new Problem(includer, null, $"includes go round in a circle: {string.Join(" -> ", [.. chain, name])}", "Remove one of the includes."));
            return;
        }
        if (!_includedFrom.TryAdd(path, includer))
        {
            Problems.Add(new Problem(includer, null, $"{name} is included twice, by {_includedFrom[path]} as well", "Remove one of the includes."));
            return;
        }
        if (chain.Count >= MaxIncludes)
        {
            Report($"includes are nested over {MaxIncludes} deep", "Include some of them higher up.");
            return;
        }

        RegistryFiles.Add(name);
        if (_files.Read(path) is not { } text)
        {
            Report("there's no such file");
            return;
        }
        if (ParseObject(text, Report) is not { } json)
        {
            return;
        }
        var ns = json["namespace"] is JsonValue value && value.TryGetValue<string>(out var own) ? own : inherited;
        if (chain.Count == 0)
        {
            Root = json;
            foreach (var key in RootKeys.Where(key => json[key] is not JsonValue v || !v.TryGetValue<string>(out var t) || t.Length == 0))
            {
                Report($"\"{key}\" is missing", $"The root registry.json needs one: \"{key}\": \"...\".");
            }
        }
        if (json["items"] is null && json["include"] is null)
        {
            Report("it has neither \"items\" nor \"include\"", "List items, or include the registry.json files that do.");
        }

        LoadIncludes(path, json, [.. chain, name], ns, only, Report);
        if (json["items"] is JsonArray items)
        {
            var nodes = items.ToList();
            for (var i = 0; i < nodes.Count; i++)
            {
                LoadItem(path, nodes[i], i, ns, only);
            }
        }
        else if (json["items"] is not null)
        {
            Report("\"items\" isn't a list");
        }
        return;

        void Report(string message, string? fix = null) => Problems.Add(new Problem(name, null, message, fix));
    }

    private static JsonObject? ParseObject(string text, Action<string, string?> report)
    {
        try
        {
            if (JsonNode.Parse(text) is JsonObject json)
            {
                // A key given twice throws only once the object is read.
                _ = json.Count;
                return json;
            }
            report("it isn't a JSON object", null);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or ArgumentException)
        {
            report($"it isn't valid JSON: {ex.Message}", null);
        }
        return null;
    }

    private void LoadIncludes(string path, JsonObject json, List<string> chain, string? ns, string? only, Action<string, string?> report)
    {
        if (json["include"] is not JsonArray includes)
        {
            if (json["include"] is not null)
            {
                report("\"include\" isn't a list of registry.json files", null);
            }
            return;
        }
        foreach (var node in includes)
        {
            if (node is not JsonValue value || !value.TryGetValue<string>(out var include))
            {
                report("\"include\" has an entry that isn't text", null);
                continue;
            }
            var trimmed = include.StartsWith("./", StringComparison.Ordinal) ? include[2..] : include;
            if (SafePath.Problem(trimmed) is { } problem)
            {
                report($"include \"{include}\" {problem}", "Use a path from this file to a registry.json in a folder under it.");
            }
            else if (SharedItem.FileName(trimmed) != FileName)
            {
                report($"include \"{include}\" isn't a registry.json", "Name the file: components/registry.json.");
            }
            else
            {
                LoadFile(Under(path, trimmed), chain, ns, only);
            }
        }
    }

    private void LoadItem(string registryFile, JsonNode? node, int index, string? ns, string? only)
    {
        var file = _files.Name(registryFile);
        var json = node?.DeepClone() as JsonObject;
        var name = json?["name"] is JsonValue value && value.TryGetValue<string>(out var text) ? text : $"items[{index}]";
        if (!_names.TryAdd(name, file))
        {
            Problems.Add(new Problem(file, name, $"another item has this name, in {_names[name]}", "Rename one: people add an item by its name."));
        }
        if (only is not null && only != name)
        {
            return;
        }
        if (_listing)
        {
            if (json is not null)
            {
                Items.Add(new Entry(name, null, json));
            }
            return;
        }
        var count = Problems.Count;

        // The files' contents first: whether their namespaces are the item's is one of the checks.
        if (json?["files"] is JsonArray files)
        {
            LoadContents(registryFile, [.. files.OfType<JsonObject>()], Report);
        }
        var item = SharedItem.Read(json, ns, _authoring, Report);
        if (json is null)
        {
            return;
        }
        foreach (var entry in (json["files"] as JsonArray ?? []).OfType<JsonObject>().Where(entry => entry["path"] is JsonValue v && v.TryGetValue<string>(out _)))
        {
            entry["path"] = Under(registryFile, (string)entry["path"]!);
        }
        if (ns is not null && json["namespace"] is null)
        {
            json["namespace"] = ns;
        }
        Items.Add(new Entry(name, Problems.Count == count ? item : null, json));
        return;

        void Report(string message, string? fix) => Problems.Add(new Problem(file, name, message, fix));
    }

    private void LoadContents(string registryFile, List<JsonObject> files, Action<string, string?> report)
    {
        var contents = new string?[files.Count];
        var errors = new string?[files.Count];
        // Eight at a time: from GitHub, each is a request.
        Parallel.For(0, files.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            if (files[i]["path"] is not JsonValue value || !value.TryGetValue<string>(out var path) || SafePath.Problem(path) is not null)
            {
                return;
            }
            try
            {
                contents[i] = _files.Read(Under(registryFile, path));
                errors[i] = contents[i] is null ? $"there's no file \"{path}\"" : null;
            }
            catch (CliException ex)
            {
                errors[i] = ex.Message;
            }
        });
        for (var i = 0; i < files.Count; i++)
        {
            if (errors[i] is { } error)
            {
                report(error, "File paths are from the registry.json that lists the item.");
            }
            if (contents[i] is { } content)
            {
                files[i]["content"] = content;
            }
        }
    }

    private static string Under(string registryFile, string path)
    {
        var slash = registryFile.LastIndexOf('/');
        return slash < 0 ? path : $"{registryFile[..slash]}/{path}";
    }
}
