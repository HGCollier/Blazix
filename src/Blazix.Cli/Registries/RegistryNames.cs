using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blazix.Cli.Registries;

/// <summary>A registry with a name in blazix.json, as in shadcn's components.json: <c>"@acme": "https://acme.com/r/{name}.json"</c>.</summary>
/// <param name="Name">The name, with its @.</param>
/// <param name="Url">An item's URL, with <c>{name}</c> where the item's name goes, and <c>{style}</c> where the project's style does.</param>
internal sealed partial record NamedRegistry(string Name, string Url)
{
    /// <summary>Blazix's own items, which need no setup: <c>@blazix/button</c> is <c>button</c>.</summary>
    public const string BuiltIn = "@blazix";

    public static bool IsName(string text) => NamePattern.IsMatch(text);

    /// <summary>What's wrong with the URL, or null when it's one add can use.</summary>
    public static string? Problem(string url)
    {
        if (!url.Contains("{name}", StringComparison.Ordinal))
        {
            return "needs {name} where the item's name goes, as in https://acme.com/r/{name}.json";
        }
        return Uri.TryCreate(Fill(url, "item", Styles.Default), UriKind.Absolute, out var filled) && ItemAddress.IsAllowed(filled)
            ? null
            : "isn't an https:// URL. Plain http:// works for localhost only";
    }

    /// <summary>The URL of one of its items.</summary>
    public Uri ItemUrl(string item, string style) => new(Fill(Url, item, style));

    private static string Fill(string url, string item, string style) =>
        url.Replace("{name}", item, StringComparison.Ordinal).Replace("{style}", style, StringComparison.Ordinal);

    [GeneratedRegex(@"^@[a-zA-Z0-9](?:[a-zA-Z0-9_-]*[a-zA-Z0-9])?\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NamePattern { get; }
}

/// <summary>The registries a project's blazix.json names, and the style its items are asked for in.</summary>
internal sealed class RegistryNames
{
    private readonly Dictionary<string, NamedRegistry> _registries;

    private RegistryNames(Dictionary<string, NamedRegistry> registries, string style) => (_registries, Style) = (registries, style);

    /// <summary>For a folder without a blazix.json.</summary>
    public static RegistryNames None { get; } = new([], Styles.Default);

    public string Style { get; }

    public IReadOnlyCollection<NamedRegistry> All => _registries.Values;

    /// <param name="config">blazix.json.</param>
    public static RegistryNames Read(JsonObject config)
    {
        var registries = new Dictionary<string, NamedRegistry>();
        if (config["registries"] is { } node)
        {
            foreach (var (name, value) in node as JsonObject ?? throw new CliException("blazix.json's \"registries\" isn't an object"))
            {
                registries[name] = ReadOne(name, value);
            }
        }
        return new RegistryNames(registries, Styles.Pick((string?)config["style"]));
    }

    private static NamedRegistry ReadOne(string name, JsonNode? value)
    {
        var shown = $"blazix.json's registry \"{Terminal.Clean(name)}\"";
        if (!NamedRegistry.IsName(name))
        {
            throw new CliException($"{shown} needs a name such as @acme: @, then letters, digits, dashes and underscores");
        }
        if (name == NamedRegistry.BuiltIn)
        {
            throw new CliException($"{shown} is Blazix's own, so it can't be another registry");
        }
        if (value is not JsonValue text || !text.TryGetValue<string>(out var url))
        {
            throw new CliException($"{shown} isn't a URL");
        }
        return NamedRegistry.Problem(url) is { } problem ? throw new CliException($"{shown} {problem}") : new NamedRegistry(name, url);
    }

    /// <param name="name">The registry's name, with its @.</param>
    /// <param name="dependent">The item that needs it, when it isn't what the person asked for.</param>
    public NamedRegistry Find(string name, ItemAddress? dependent = null)
    {
        if (_registries.TryGetValue(name, out var registry))
        {
            return registry;
        }
        var why = dependent is null ? "" : $"{dependent} depends on an item of {name}. ";
        throw new CliException($"{why}blazix.json has no registry {name}. Add it with its URL: {Dnx.Command($"registry add {name}=https://.../{{name}}.json")}");
    }
}
