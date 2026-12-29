using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blazix.Cli;

/// <param name="Services">Services its components inject, which the app registers in Program.cs.</param>
/// <param name="Packages">
/// Packages its components build on, besides Blazix.Primitives. A Blazix package is added at the CLI's version, and another
/// at the version after its @, as in Markdig@1.6.0.
/// </param>
/// <param name="Page">
/// A block's page (Blocks/Login03/Login.razor), the one of its files with the @page directive; null for a component.
/// A block is a page and the parts it's made of, which <c>add</c> copies beside the app's pages rather than into
/// componentsDir.
/// </param>
internal sealed record RegistryItem(string Name, string Description, string[] Files, string[] Dependencies, bool UsesPrimitives, string[] Services, string[] Packages, string? Page = null)
{
    public bool IsBlock => Page is not null;

    /// <summary>What it is in the registry format's words: a block, C# alone (utils), or a component.</summary>
    public string Type
    {
        get
        {
            if (IsBlock)
            {
                return "registry:block";
            }
            return Array.TrueForAll(Files, file => file.EndsWith(".cs", StringComparison.Ordinal)) ? "registry:lib" : "registry:ui";
        }
    }
}

internal static partial class Registry
{
    // The registry project's namespace, which every embedded file is written in. Components are
    // rewritten to the app's components namespace, setup files (TailwindWatcher.cs) to its root namespace.
    private const string SourceNamespace = "Blazix.Registry";

    private static readonly Assembly Assembly = typeof(Registry).Assembly;

    public static string Read(string name)
    {
        using var stream = Assembly.GetManifestResourceStream(name) ?? throw new CliException($"registry file '{name}' is missing");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static IReadOnlyList<RegistryItem> All()
    {
        var root = JsonNode.Parse(Read("registry.json"))!["items"]!.AsObject();
        return [.. root.Select(kv => new RegistryItem(
            kv.Key,
            (string?)kv.Value!["description"] ?? "",
            [.. kv.Value["files"]!.AsArray().Select(f => (string)f!)],
            kv.Value["dependencies"]?.AsArray().Select(d => (string)d!).ToArray() ?? [],
            (bool?)kv.Value["usesPrimitives"] ?? false,
            kv.Value["services"]?.AsArray().Select(s => (string)s!).ToArray() ?? [],
            kv.Value["packages"]?.AsArray().Select(p => (string)p!).ToArray() ?? [],
            (string?)kv.Value["page"]))];
    }

    /// <summary>A package's id, and its version: the one after its @, or else the CLI's <paramref name="cliVersion"/>.</summary>
    public static (string Id, string Version) Package(string package, string cliVersion)
    {
        var at = package.IndexOf('@');
        return at < 0 ? (package, cliVersion) : (package[..at], package[(at + 1)..]);
    }

    /// <summary>The requested items plus their dependencies, dependencies first.</summary>
    public static List<RegistryItem> Resolve(IEnumerable<string> names)
    {
        var all = All().ToDictionary(i => i.Name);
        var ordered = new List<RegistryItem>();
        var seen = new HashSet<string>();

        foreach (var name in names)
        {
            Visit(name);
        }
        return ordered;

        void Visit(string name)
        {
            if (!all.TryGetValue(name, out var item))
            {
                throw new CliException($"unknown item '{name}'. Available: {string.Join(", ", all.Keys)}");
            }
            if (!seen.Add(name))
            {
                return;
            }
            foreach (var dependency in item.Dependencies)
            {
                Visit(dependency);
            }
            ordered.Add(item);
        }
    }

    public static string RewriteComponentNamespace(string source, string ns) =>
        source.Replace(SourceNamespace, ns, StringComparison.Ordinal);

    public static string RewriteRootNamespace(string source, string rootNamespace) =>
        RootNamespaceLine.Replace(source, $"$1 {rootNamespace}$2");

    [GeneratedRegex(@"^(using|namespace) Blazix\.Registry(;?)\r?$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RootNamespaceLine { get; }
}
