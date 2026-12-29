using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blazix.Cli.Registries;

/// <summary>A registry with a name in blazix.json, as in shadcn's components.json: <c>"@acme": "https://acme.com/r/{name}.json"</c>.</summary>
/// <param name="Name">The name, with its @.</param>
/// <param name="Url">
/// An item's URL, with <c>{name}</c> where the item's name goes, and <c>{style}</c> where the project's style does. In it, the
/// parameters and the headers, <c>${ACME_TOKEN}</c> is the environment variable's value.
/// </param>
internal sealed partial record NamedRegistry(string Name, string Url)
{
    /// <summary>Added to the URL's query.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; init; } = new Dictionary<string, string>();

    /// <summary>Sent with each request to the registry's server.</summary>
    public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>();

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
        return Uri.TryCreate(Variable.Replace(Fill(url, "item", Styles.Default), "x"), UriKind.Absolute, out var filled) && ItemAddress.IsAllowed(filled)
            ? null
            : "isn't an https:// URL. Plain http:// works for localhost only";
    }

    /// <summary>The request for one of its items, with its keys. An environment variable that isn't set is an error, before anything is sent.</summary>
    public RegistryRequest Item(string item, string style)
    {
        List<string> texts = [Url, .. Parameters.Values, .. Headers.Values];
        List<string> variables = [.. texts.SelectMany(text => Variable.Matches(text)).Select(match => match.Groups[1].Value).Distinct()];
        if (variables.Where(variable => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable))).ToList() is { Count: > 0 } missing)
        {
            throw new CliException($"{Name} needs {(missing.Count == 1 ? "the environment variable" : "the environment variables")} {string.Join(" and ", missing)}. Set {(missing.Count == 1 ? "it" : "them")}, then try again");
        }
        var filled = Fill(Url, item, style);
        var shown = filled.Split('?')[0];
        var query = string.Join('&', Parameters.Select(parameter => $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(Expand(parameter.Value))}"));
        var address = Expand(filled);
        if (query.Length > 0)
        {
            address += (address.Contains('?', StringComparison.Ordinal) ? "&" : "?") + query;
        }
        return Uri.TryCreate(address, UriKind.Absolute, out var url) && ItemAddress.IsAllowed(url)
            ? new RegistryRequest(url, shown, Headers.ToDictionary(header => header.Key, header => Expand(header.Value)), variables)
            : throw new CliException($"{Name}'s URL, {shown}, isn't an https:// URL: check {string.Join(" and ", variables)}");
    }

    private static string Expand(string text) => Variable.Replace(text, match => Environment.GetEnvironmentVariable(match.Groups[1].Value)!.Trim());

    // shadcn's syntax.
    [GeneratedRegex(@"\$\{(\w+)\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Variable { get; }

    private static string Fill(string url, string item, string style) =>
        url.Replace("{name}", item, StringComparison.Ordinal).Replace("{style}", style, StringComparison.Ordinal);

    [GeneratedRegex(@"^@[a-zA-Z0-9](?:[a-zA-Z0-9_-]*[a-zA-Z0-9])?\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NamePattern { get; }
}

/// <summary>The registries a project's blazix.json names, and the style its items are asked for in.</summary>
internal sealed class RegistryNames
{
    private readonly Dictionary<string, NamedRegistry> _registries;
    private string _listNote = "";

    private RegistryNames(Dictionary<string, NamedRegistry> registries, string style) => (_registries, Style) = (registries, style);

    /// <summary>For a folder without a blazix.json.</summary>
    public static RegistryNames None { get; } = new([], Styles.Default);

    public string Style { get; }

    public IReadOnlyCollection<NamedRegistry> All => _registries.Values;

    /// <summary>The ones of them that are from the public list rather than blazix.json.</summary>
    public IReadOnlyList<NamedRegistry> Listed { get; private init; } = [];

    /// <summary>
    /// These, and the ones of <paramref name="addresses"/> (<c>@acme</c>, <c>@acme/button</c>) that only the public list names.
    /// It's read when there are any. That it can't be read is a part of the error for the name, in <see cref="Find"/>.
    /// </summary>
    public RegistryNames WithListed(IEnumerable<string> addresses)
    {
        List<string> unknown = [.. addresses.Select(address => address.Split('/')[0]).Where(name => NamedRegistry.IsName(name) && name != NamedRegistry.BuiltIn && !_registries.ContainsKey(name)).Distinct()];
        if (unknown.Count == 0)
        {
            return this;
        }
        try
        {
            var listed = RegistryDirectory.Find(unknown);
            var all = _registries.Values.Concat(listed).ToDictionary(registry => registry.Name);
            return new RegistryNames(all, Style) { Listed = listed, _listNote = $", and it isn't on the public list ({RegistryDirectory.Page})" };
        }
        catch (CliException ex)
        {
            return new RegistryNames(_registries, Style) { _listNote = $", and the public list couldn't be read: {ex.Message.TrimEnd('.')}" };
        }
    }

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
        // A URL alone, or an object with one: shadcn's two forms.
        var address = value is JsonObject json ? json["url"] : value;
        if (address is not JsonValue text || !text.TryGetValue<string>(out var url))
        {
            throw new CliException($"{shown} has no URL");
        }
        if (NamedRegistry.Problem(url) is { } problem)
        {
            throw new CliException($"{shown} {problem}");
        }
        return new NamedRegistry(name, url) { Parameters = ReadTexts(value, "params", shown), Headers = ReadTexts(value, "headers", shown) };
    }

    private static Dictionary<string, string> ReadTexts(JsonNode? value, string key, string shown)
    {
        var texts = new Dictionary<string, string>();
        if ((value as JsonObject)?[key] is not { } node)
        {
            return texts;
        }
        foreach (var (name, entry) in node as JsonObject ?? throw new CliException($"{shown}: \"{key}\" isn't an object"))
        {
            texts[name] = entry is JsonValue text && text.TryGetValue<string>(out var content)
                ? content
                : throw new CliException($"{shown}: \"{Terminal.Clean(name)}\" in \"{key}\" isn't text");
        }
        return texts;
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
        throw new CliException($"{why}blazix.json has no registry {name}{(dependent is null ? _listNote : "")}. Add it with its URL: {Dnx.Command($"registry add {name}=https://.../{{name}}.json")}");
    }
}
