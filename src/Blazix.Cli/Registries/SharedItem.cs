using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blazix.Cli.Registries;

/// <summary>A problem in a registry: where it is, what's wrong, and how to fix it.</summary>
/// <param name="File">The registry.json it's in.</param>
/// <param name="Item">The item's name, or its index when it has none; null when it's about the whole file.</param>
internal sealed record Problem(string File, string? Item, string Message, string? Fix = null);

/// <param name="Path">Where the file is in the registry, from the registry.json that lists it.</param>
/// <param name="Type">What it is, which decides where add puts it: <c>registry:ui</c>, <c>registry:page</c>...</param>
/// <param name="Target">Where add puts it instead: <c>~/AGENTS.md</c>, <c>@ui/DateField/DateField.razor</c>.</param>
/// <param name="Content">The file's text. A built item has it; an item in a registry.json doesn't.</param>
internal sealed record SharedFile(string Path, string Type, string? Target, string? Content);

/// <summary>
/// An item of a registry other than Blazix's own, in shadcn's registry-item.json format: the fields and types are the same,
/// except that dependencies are NuGet packages, and that <see cref="Namespace"/> and <see cref="Services"/> are Blazix's.
/// </summary>
/// <param name="Namespace">The namespace its code is written in, which add changes to the app's components' namespace.</param>
/// <param name="Services">Services its components inject, which the app registers in Program.cs.</param>
/// <param name="Font">A registry:font's font.</param>
/// <param name="Config">A registry:base's settings for a new project.</param>
internal sealed partial record SharedItem(string Name, string Type, string? Namespace, string[] Dependencies, string[] RegistryDependencies,
    string[] Services, SharedFile[] Files, JsonObject? CssVars, JsonObject? Css, Dictionary<string, string> EnvVars, string? Docs,
    SharedFont? Font = null, string? Title = null, SharedConfig? Config = null)
{
    public const string ItemSchema = "https://blazix-ui.com/schema/registry-item.json";

    /// <summary>Types whose files have their own place in the app, so they need no target.</summary>
    private static readonly string[] PlacedTypes = ["registry:ui", "registry:component", "registry:block", "registry:lib", "registry:page"];

    /// <summary>The types an item can have.</summary>
    public static readonly string[] Types = [.. PlacedTypes, "registry:file", "registry:theme", "registry:style", "registry:base", "registry:font", "registry:item"];

    private static readonly string[] FileTypes = [.. PlacedTypes, "registry:file", "registry:item"];

    private static readonly string[] Placeholders = ["@ui/", "@components/", "@lib/", "@pages/"];

    // Otherwise a key given twice throws only once its object is read, wherever that is.
    private static readonly JsonDocumentOptions NoDuplicates = new() { AllowDuplicateProperties = false };

    /// <summary>A registry's JSON. It throws <see cref="JsonException"/> for a key given twice too.</summary>
    public static JsonNode? Parse(string text) => JsonNode.Parse(text, documentOptions: NoDuplicates);

    /// <summary>Whether its cssVars are new values for the variables of the project's theme.</summary>
    public bool IsTheme => Type is "registry:theme" or "registry:style" or "registry:base";

    /// <summary>
    /// Whether it's only files with a target of their own (an .editorconfig, AGENTS.md), which go into any folder: no
    /// blazix.json needed.
    /// </summary>
    public bool IsUniversal => Type is "registry:item" or "registry:file" && CssVars is null && Css is null && Dependencies.Length == 0
        && Services.Length == 0 && EnvVars.Count == 0
        && Files.All(file => file.Type is "registry:file" or "registry:item" && file.Target is { } target && !target.StartsWith('@'));

    /// <summary>
    /// Reads an item, reporting what's wrong with it to <paramref name="report"/> (the message, then the fix) rather than stopping at
    /// the first problem. Null when it's too broken to use.
    /// </summary>
    /// <param name="node">The item's JSON.</param>
    /// <param name="registryNamespace">The registry.json's namespace, for an item without its own.</param>
    /// <param name="authoring">Whether to report what add would ignore as well: fields for React projects.</param>
    /// <param name="report">Called for each problem.</param>
    public static SharedItem? Read(JsonNode? node, string? registryNamespace, bool authoring, Action<string, string?> report)
    {
        if (node is not JsonObject json)
        {
            report("an item is an object", null);
            return null;
        }
        var broken = false;
        var name = Text(json, "name", Fail);
        if (name is null)
        {
            Fail("\"name\" is missing", "Give the item a name: people add it by that.");
        }
        else if (!IsName(name))
        {
            Fail($"\"{name}\" can't be a name", "Use letters, digits, dots, dashes and underscores, with / between folders.");
        }
        else if (authoring && name.Equals("registry", StringComparison.OrdinalIgnoreCase))
        {
            Fail($"\"{name}\" can't be a name", "build writes the registry's own list to registry.json, where this item would go.");
        }

        var type = Text(json, "type", Fail);
        if (type is null || !Types.Contains(type))
        {
            Fail(type is null ? "\"type\" is missing" : $"\"{type}\" isn't a type blazix can add", TypeFix(type, Types));
        }

        var ns = Text(json, "namespace", Fail) ?? registryNamespace;
        if (ns is not null && !DottedName.IsMatch(ns))
        {
            Fail($"\"{ns}\" isn't a namespace", "Use the namespace in your blazix.json, such as Acme.Components.UI.");
        }

        var dependencies = Texts(json, "dependencies", Fail);
        foreach (var dependency in dependencies.Where(d => !NuGetPackage.IsMatch(d)))
        {
            Fail($"\"{dependency}\" isn't a NuGet package", "Write a package's ID, with @ and a version to pin it: NodaTime@3.2.0.");
        }
        foreach (var service in Texts(json, "services", Fail).Where(s => !DottedName.IsMatch(s)))
        {
            Fail($"\"{service}\" isn't the name of a service", "Write the class's name: DateFieldState.");
        }

        var files = ReadFiles(json, name, Fail);
        if (authoring)
        {
            if (json["font"] is not null && type != "registry:font")
            {
                Fail("\"font\" is for a registry:font", "Make the font an item of its own, and list it in registryDependencies.");
            }
            if (json["config"] is not null && type != "registry:base")
            {
                Fail("\"config\" is for a registry:base", "Make the item a registry:base, or leave it out.");
            }
            ReportReactFields(json, Fail);
        }
        var env = new Dictionary<string, string>();
        foreach (var (key, value) in Object(json, "envVars", Fail) ?? [])
        {
            if (value is JsonValue v && v.TryGetValue<string>(out var text))
            {
                env[key] = text;
            }
            else
            {
                Fail($"envVars' \"{key}\" isn't text");
            }
        }
        var cssVars = Object(json, "cssVars", Fail);
        var css = Object(json, "css", Fail);
        var font = type == "registry:font" ? SharedFont.Read(json["font"], name, Fail) : null;
        var config = type == "registry:base" && Object(json, "config", Fail) is { } settings ? SharedConfig.Read(settings, Fail) : null;
        SharedCss.Check(cssVars, css, Fail);
        var item = new SharedItem(name ?? "", type ?? "", ns, dependencies, Texts(json, "registryDependencies", Fail), Texts(json, "services", fail: null),
            files, cssVars, css, env, Text(json, "docs", Fail), font, Text(json, "title", Fail), config);
        CheckNamespaces(item, Fail);
        return broken ? null : item;

        void Fail(string message, string? fix = null)
        {
            broken = true;
            report(message, fix);
        }
    }

    private static SharedFile[] ReadFiles(JsonObject json, string? item, Action<string, string?> fail)
    {
        if (json["files"] is null)
        {
            return [];
        }
        if (json["files"] is not JsonArray array)
        {
            fail("\"files\" isn't a list", null);
            return [];
        }
        var files = new List<SharedFile>();
        foreach (var node in array)
        {
            if (node is not JsonObject file || Text(file, "path", fail) is not { } path)
            {
                fail("a file has no \"path\"", null);
                continue;
            }
            if (SafePath.Problem(path) is { } problem)
            {
                fail($"file \"{path}\" {problem}", "Use a path from the registry.json that lists the item.");
            }
            var type = Text(file, "type", fail);
            if (type is null || !FileTypes.Contains(type))
            {
                fail($"file \"{path}\": {(type is null ? "\"type\" is missing" : $"\"{type}\" isn't a type blazix can add")}", TypeFix(type, FileTypes));
            }
            var target = Text(file, "target", fail);
            CheckTarget(path, type, target, fail);
            files.Add(new SharedFile(path, type ?? "", target, Text(file, "content", fail)));
        }
        // Two files of a component go in one folder, by their names.
        foreach (var same in files.Where(f => f.Target is null).GroupBy(f => (f.Type, FileName(f.Path).ToUpperInvariant())).Where(g => g.Count() > 1))
        {
            fail($"{string.Join(" and ", same.Select(f => $"\"{f.Path}\""))} of {item} would both be {FileName(same.First().Path)}", "Give one a target.");
        }
        return [.. files];
    }

    private static void CheckTarget(string path, string? type, string? target, Action<string, string?> fail)
    {
        if (target is null)
        {
            if (type is "registry:file" or "registry:item")
            {
                fail($"file \"{path}\" needs a \"target\"", "Say where it goes: ~/ is the project's folder, as in ~/.editorconfig.");
            }
            return;
        }
        var placeholder = Array.Find(Placeholders, p => target.StartsWith(p, StringComparison.Ordinal));
        if (target.StartsWith('@') && placeholder is null)
        {
            fail($"file \"{path}\": blazix has no place called {target.Split('/')[0]}/", $"A target can start with ~/ or {string.Join(", ", Placeholders)}.");
            return;
        }
        var start = placeholder ?? (target.StartsWith("~/", StringComparison.Ordinal) ? "~/" : "");
        var rest = target[start.Length..];
        if (SafePath.Problem(rest) is { } problem)
        {
            fail($"file \"{path}\": its target \"{target}\" {problem}", "A target is a file inside the project.");
        }
    }

    /// <summary>
    /// Code in a namespace add won't change would keep the author's, where the app's _Imports.razor doesn't look: every
    /// namespace it declares has to be the item's, or one under it.
    /// </summary>
    private static void CheckNamespaces(SharedItem item, Action<string, string?> fail)
    {
        foreach (var file in item.Files.Where(f => f.Content is not null && SharedCode.IsCode(f.Path)))
        {
            foreach (var declared in SharedCode.DeclaredNamespaces(file.Path, file.Content!))
            {
                if (item.Namespace is null)
                {
                    fail($"file \"{file.Path}\" is in the namespace {declared}, and the item doesn't say which is its own",
                        "Set \"namespace\" in registry.json to your components' namespace (blazix.json's), so add can change it to the app's.");
                }
                else if (declared != item.Namespace && !declared.StartsWith(item.Namespace + ".", StringComparison.Ordinal))
                {
                    fail($"file \"{file.Path}\" is in the namespace {declared}, not {item.Namespace}", "add changes only the item's namespace to the app's.");
                }
            }
        }
    }

    private static void ReportReactFields(JsonObject json, Action<string, string?> fail)
    {
        if (json["tailwind"] is not null)
        {
            fail("\"tailwind\" is for Tailwind 3", "Use cssVars.theme and css.");
        }
        if (json["devDependencies"] is JsonArray { Count: > 0 })
        {
            fail("\"devDependencies\" are npm's", "List NuGet packages in dependencies.");
        }
    }

    private static string TypeFix(string? type, string[] allowed) => type switch
    {
        "registry:hook" => "Blazor has no hooks. For a C# class, use registry:lib.",
        _ => $"Use one of {string.Join(", ", allowed)}.",
    };

    public static bool IsName(string text) => ItemName.IsMatch(text);

    public static string FileName(string path) => path[(path.LastIndexOf('/') + 1)..];

    /// <summary>The field's text, or null when it has none.</summary>
    public static string? Text(JsonObject json, string key) => json[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static string? Text(JsonObject json, string key, Action<string, string?> fail)
    {
        if (json[key] is not { } node)
        {
            return null;
        }
        if (node is JsonValue value && value.TryGetValue<string>(out var text))
        {
            return text;
        }
        fail($"\"{key}\" isn't text", null);
        return null;
    }

    private static string[] Texts(JsonObject json, string key, Action<string, string?>? fail)
    {
        if (json[key] is not { } node)
        {
            return [];
        }
        if (node is JsonArray array && array.All(e => e?.GetValueKind() == JsonValueKind.String))
        {
            return [.. array.Select(e => e!.GetValue<string>())];
        }
        fail?.Invoke($"\"{key}\" isn't a list of text", null);
        return [];
    }

    private static JsonObject? Object(JsonObject json, string key, Action<string, string?> fail)
    {
        switch (json[key])
        {
            case null:
                return null;
            case JsonObject value:
                return value;
            default:
                fail($"\"{key}\" isn't an object", null);
                return null;
        }
    }

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]*(?:/[a-zA-Z0-9][a-zA-Z0-9._-]*)*\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ItemName { get; }

    [GeneratedRegex(@"^[\p{L}_][\p{L}\p{Nd}_]*(?:\.[\p{L}_][\p{L}\p{Nd}_]*)*\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DottedName { get; }

    // NuGet's own rule for an ID, and a version, floating or not.
    [GeneratedRegex(@"^\w+(?:[.-]\w+)*(?:@[0-9*][0-9A-Za-z.*+-]*)?\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NuGetPackage { get; }
}
