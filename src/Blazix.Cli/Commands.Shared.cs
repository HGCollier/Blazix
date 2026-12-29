using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Blazix.Cli.Registries;

namespace Blazix.Cli;

/// <summary>Other people's registries: build and registry validate make one, and add and diff take items from one.</summary>
internal static partial class Commands
{
    // The components' markup and C# as they are, rather than with < and " escaped: people read these files too.
    internal static readonly JsonSerializerOptions RegistryJson = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// shadcn's build: a JSON file for each item of a registry.json, with its files' contents, which add reads from any static
    /// host. Nothing is written when the registry has a problem.
    /// </summary>
    public static int Build(Options options)
    {
        var (source, _) = LoadLocalRegistry(options);
        if (source.Problems.Count > 0)
        {
            PrintProblems(source);
            return 1;
        }
        var output = Path.GetFullPath(options.Output ?? "wwwroot/r");
        var catalog = new JsonArray();
        foreach (var entry in source.Items)
        {
            var item = new JsonObject { ["$schema"] = SharedItem.ItemSchema };
            foreach (var (key, value) in entry.Json.Where(field => field.Key != "$schema"))
            {
                item[key] = value?.DeepClone();
            }
            WriteJson(SafePath.Resolve(output, entry.Name + ".json"), item);

            // The registry's own list has everything but the contents.
            var listed = entry.Json.DeepClone().AsObject();
            foreach (var file in (listed["files"] as JsonArray ?? []).OfType<JsonObject>())
            {
                file.Remove("content");
            }
            catalog.Add((JsonNode)listed);
        }
        var registry = source.Root.DeepClone().AsObject();
        registry.Remove("include");
        registry["items"] = catalog;
        WriteJson(Path.Combine(output, "registry.json"), registry);
        Console.WriteLine($"Built {Count(source.Items.Count, "item")} into {Path.GetRelativePath(Directory.GetCurrentDirectory(), output).Replace('\\', '/')}.");
        return 0;
    }

    /// <summary>shadcn's registry validate: every problem of a registry.json and the ones it includes, or of a GitHub repository's.</summary>
    public static int ValidateRegistry(Options options)
    {
        var github = options.Items is [var name] && !File.Exists(name) && !name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && !name.StartsWith('.')
            ? GitHubSource.Parse(name)
            : null;
        var source = github is null ? LoadLocalRegistry(options).Source : RegistrySource.Load(new GitHubRegistryFiles(github), authoring: true);
        if (source.Problems.Count > 0)
        {
            PrintProblems(source);
            return 1;
        }
        Console.WriteLine($"The registry is valid: {Count(source.Items.Count, "item")} in {Count(source.RegistryFiles.Count, "file")}.");
        foreach (var file in source.RegistryFiles)
        {
            Console.WriteLine($"  {file}");
        }
        return 0;
    }

    private static (RegistrySource Source, string Directory) LoadLocalRegistry(Options options)
    {
        if (options.Items.Count > 1)
        {
            throw new CliException("give one registry.json");
        }
        var path = Path.GetFullPath(options.Items is [var given] ? given : "registry.json");
        if (Directory.Exists(path))
        {
            path = Path.Combine(path, "registry.json");
        }
        if (!File.Exists(path))
        {
            throw new CliException($"there's no {Path.GetRelativePath(Directory.GetCurrentDirectory(), path).Replace('\\', '/')}. A registry's items are listed in a registry.json: see {DocsSite}/docs/registry");
        }
        if (Path.GetFileName(path) != "registry.json")
        {
            throw new CliException($"{Path.GetFileName(path)} has to be called registry.json");
        }
        var directory = Path.GetDirectoryName(path)!;
        return (RegistrySource.Load(new LocalRegistryFiles(directory), authoring: true), directory);
    }

    private static void PrintProblems(RegistrySource source)
    {
        Console.WriteLine($"The registry has {Count(source.Problems.Count, "problem")}:");
        foreach (var file in source.Problems.GroupBy(problem => problem.File))
        {
            Console.WriteLine($"\n{file.Key}");
            foreach (var problem in file)
            {
                Console.WriteLine(Terminal.Clean($"  - {(problem.Item is null ? "" : problem.Item + ": ")}{problem.Message}"));
                if (problem.Fix is not null)
                {
                    Console.WriteLine($"    {Terminal.Clean(problem.Fix)}");
                }
            }
        }
    }

    private static string Count(int count, string noun) => $"{count} {noun}{(count == 1 ? "" : "s")}";

    private static void WriteJson(string path, JsonObject json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json.ToJsonString(RegistryJson) + "\n");
    }

    private static bool HasConfig(Options options) => FindConfigured(options) is not null;

    /// <summary>
    /// The project whose blazix.json has the settings, which is the library when apps share one, or null when there's no project
    /// or init hasn't set it up. It prints nothing: the command says which project it uses.
    /// </summary>
    private static Workspace? FindConfigured(Options options)
    {
        try
        {
            var workspace = Workspace.Of(ComponentsProject(options, quiet: true));
            return workspace.Components.Exists(ConfigFile) ? workspace : null;
        }
        catch (CliException)
        {
            return null;
        }
    }

    /// <summary>
    /// The registries the project's blazix.json names, none without one, and the ones on the public list that the command was
    /// given. Not the ones that items depend on: what names those is someone else's.
    /// </summary>
    internal static RegistryNames NamedRegistries(Options options) =>
        NamedRegistries(FindConfigured(options)?.Components.ReadConfig(), options);

    private static RegistryNames NamedRegistries(JsonObject? config, Options options) =>
        (config is null ? RegistryNames.None : RegistryNames.Read(config)).WithListed(options.Items);

    /// <summary>shadcn's registry add: names registries in blazix.json, so add takes their items as @acme/button.</summary>
    public static int AddRegistries(Options options)
    {
        if (options.Items.Count == 0)
        {
            throw new CliException($"say which: 'blazix registry add @acme' for one on the public list ({RegistryDirectory.Page}), or 'blazix registry add @acme=https://acme.com/r/{{name}}.json'");
        }
        // With a library, its blazix.json: every app that shares it can add from the registry.
        var (workspace, config) = Configured(options);
        var file = workspace.Components.OutputPrefix + ConfigFile;
        // What's there is checked first, so an edit by hand that went wrong is said now.
        var names = RegistryNames.Read(config).WithListed(options.Items.Where(item => !item.Contains('=', StringComparison.Ordinal)));
        var added = options.Items.Select(item => ReadRegistry(item, names)).ToList();
        var registries = config["registries"] as JsonObject ?? [];
        var changed = false;
        foreach (var registry in added)
        {
            if (registries.ContainsKey(registry.Name))
            {
                Console.WriteLine($"  kept {registry.Name} (already in {file}; edit it there to change it)");
                continue;
            }
            registries[registry.Name] = registry.Url;
            changed = true;
            Console.WriteLine($"  added {registry.Name} to {file}. Add its items with: {Dnx.Command($"add {registry.Name}/<item>")}");
        }
        if (changed)
        {
            config["registries"] = registries;
            WriteConfig(workspace.Components, config);
        }
        return 0;
    }

    private static NamedRegistry ReadRegistry(string text, RegistryNames names)
    {
        var equals = text.IndexOf('=');
        var name = equals < 0 ? text : text[..equals];
        if (!NamedRegistry.IsName(name))
        {
            throw new CliException($"'{Terminal.Clean(name)}' can't be a registry's name. Use one such as @acme: @, then letters, digits, dashes and underscores");
        }
        if (name == NamedRegistry.BuiltIn)
        {
            throw new CliException($"{name} is Blazix's own registry, which needs no setup");
        }
        if (equals < 0)
        {
            return names.Find(name);
        }
        var url = text[(equals + 1)..];
        return NamedRegistry.Problem(url) is { } problem ? throw new CliException($"{name}'s URL {problem}") : new NamedRegistry(name, url);
    }

    /// <summary>Items that are only files with a target (an .editorconfig, AGENTS.md) into a folder init hasn't set up, or one without a project.</summary>
    private static int AddUniversal(SharedPlan shared, Options options)
    {
        if (options.Path is not null)
        {
            throw NothingToMove(shared.Items[^1].Address);
        }
        var root = Path.GetFullPath(options.Project ?? ".");
        if (File.Exists(root))
        {
            root = Path.GetDirectoryName(root)!;
        }
        var files = shared.Items.SelectMany(item => item.Item.Files)
            .Select(file => file with { Target = file.Target!.StartsWith("~/", StringComparison.Ordinal) ? file.Target[2..] : file.Target })
            .Select(file => (file.Target, Full: SafePath.Resolve(root, file.Target!), file.Content))
            .ToList();
        if (options.IsPreview)
        {
            var preview = new Preview(root);
            foreach (var (_, full, content) in files)
            {
                preview.Write(full, content!, options.Overwrite, merged: false);
            }
            if (PrintPreview(preview, options))
            {
                Preview.PrintNextSteps();
            }
            return 0;
        }
        foreach (var (target, full, content) in files)
        {
            if (File.Exists(full) && !options.Overwrite)
            {
                Console.WriteLine($"  kept {target} (already exists; --overwrite to replace)");
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
            Console.WriteLine($"  wrote {target}");
        }
        Console.WriteLine($"\nAdded {string.Join(", ", shared.Items.Select(item => item.Address))}.");
        PrintDocs(shared.Items);
        return 0;
    }

    /// <summary>Writes one item of another registry, with its CSS, settings and packages. Returns its pages.</summary>
    private static List<string> WriteShared(SharedTarget target, SharedAddition addition, List<SharedTarget.Placed> files, SharedFontFiles? font, bool boldAccent, Options options, string version)
    {
        var item = addition.Item;
        foreach (var file in files)
        {
            file.Project.WriteFile(file.Relative, file.Content, options.Overwrite);
        }
        var workspace = target.Workspace;
        foreach (var ns in target.Usings(files))
        {
            if (ns == target.Namespace)
            {
                AddComponentUsings(workspace, ns);
            }
            else
            {
                AddPartUsings(workspace, ns);
            }
        }
        if (font is not null)
        {
            addition = addition with { Item = WriteSharedFont(workspace.Styles, item, item.Font!, font) };
        }
        WriteSharedCss(workspace, addition, boldAccent, options.Overwrite);
        WriteSettings(workspace, item);
        // An app has its library's packages too.
        var project = target.Projects(files)[0];
        foreach (var (id, packageVersion) in item.Dependencies.Select(SharedPackage))
        {
            if (!options.SkipPackage)
            {
                // Blazix's packages are released together, so one without a version is the CLI's.
                project.EnsurePackage(id, packageVersion ?? (id.StartsWith("Blazix.", StringComparison.OrdinalIgnoreCase) ? version : null));
            }
            // The author's icons, whichever set the app's own components use.
            if (Icons.Libraries.FirstOrDefault(library => string.Equals(Icons.Package(library), id, StringComparison.OrdinalIgnoreCase)) is { } icons)
            {
                foreach (var each in workspace.Projects.Where(each => each != workspace.Components || project == each))
                {
                    each.AddRazorUsings("Blazix.Icons", Icons.Namespace(icons));
                }
            }
        }
        return [.. files.Where(file => file.IsPage).Select(file => file.Relative)];
    }

    private sealed record SharedFontFiles(Font Font, Fonts.Files Files);

    /// <summary>The fonts of the registry:font items, downloaded: a failed download leaves the project as it was.</summary>
    private static Dictionary<SharedAddition, SharedFontFiles> DownloadSharedFonts(SharedPlan shared, Options options, string assetPath)
    {
        var fonts = new Dictionary<SharedAddition, SharedFontFiles>();
        using var http = new HttpClient();
        foreach (var addition in shared.Items)
        {
            if (addition.Item.Font is not { } wanted)
            {
                continue;
            }
            var title = HeaderText.Replace(addition.Item.Title ?? addition.Item.Name, " ").Trim();
            var font = wanted.Resolve(title);
            if (!options.IsPreview)
            {
                Console.WriteLine($"  downloading {title} ({font.Package} {font.Version})");
            }
            fonts[addition] = new SharedFontFiles(font, Fonts.Download(font, http, "your stylesheets import it", assetPath, wanted.Weights));
        }
        return fonts;
    }

    // What the summary in theme.css's header is split by.
    [GeneratedRegex(@"[^\p{L}\p{Nd}_-]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HeaderText { get; }

    /// <summary>
    /// Writes a font's files, and gives it to the theme when it's the body's or the titles' (--font-heading), as init --font does.
    /// Returns the item with what's left for Styles/registry.css, as its cssVars and css: another token, and what its selector uses.
    /// </summary>
    private static SharedItem WriteSharedFont(Project styles, SharedItem item, SharedFont wanted, SharedFontFiles font)
    {
        const string themeFile = "Styles/theme.css";
        WriteFontFiles(styles, font.Font, font.Files);
        var theme = styles.Exists(themeFile) ? styles.ReadText(themeFile) : "";
        var import = $"@import \"./Fonts/{font.Font.Name}.css\";";
        var body = wanted.IsBody ? Theme.WithBodyFont(theme, wanted.Variable, wanted.Family, font.Font.Title) : null;
        string? themed = null;
        if (body is not null)
        {
            themed = body;
        }
        else if (wanted.Variable == "font-heading" && Theme.Sets(theme, "@theme", wanted.Variable))
        {
            themed = Theme.WithHeadingFont(theme, wanted.Family, font.Font.Title);
        }
        else if (Theme.Sets(theme, "@theme", wanted.Variable))
        {
            themed = Theme.WithValues(theme, [(wanted.Variable, wanted.Family)], [], []);
        }

        var css = item.Css?.DeepClone().AsObject() ?? [];
        var cssVars = item.CssVars?.DeepClone().AsObject() ?? [];
        if (themed is not null)
        {
            themed = Theme.WithImport(themed, import);
            if (themed != theme)
            {
                styles.UpdateFile(themeFile, themed);
            }
        }
        else
        {
            css[import.TrimEnd(';')] = new JsonObject();
            var tokens = cssVars["theme"] as JsonObject ?? [];
            cssVars["theme"] = tokens;
            tokens[wanted.Variable] = wanted.Family;
        }
        if (body is null && wanted.Selector is { } selector)
        {
            var layer = css["@layer base"] as JsonObject ?? [];
            css["@layer base"] = layer;
            var rule = layer[selector] as JsonObject ?? [];
            layer[selector] = rule;
            rule[$"@apply {wanted.Variable}"] = new JsonObject();
        }
        return item with { Css = css.Count == 0 ? null : css, CssVars = cssVars.Count == 0 ? null : cssVars };
    }

    private static (string Id, string? Version) SharedPackage(string package) =>
        package.Split('@') is [var id, var version] ? (id, version) : (package, null);

    private static void WriteSharedCss(Workspace workspace, SharedAddition addition, bool boldAccent, bool overwrite)
    {
        var item = addition.Item;
        if (item.CssVars is null && item.Css is null)
        {
            return;
        }
        // With a library, the CSS goes beside its theme, and its own app.css imports it, so every app has it.
        var styles = workspace.Styles;
        const string themeFile = "Styles/theme.css";
        const string appFile = "Styles/app.css";
        var theme = styles.Exists(themeFile) ? styles.ReadText(themeFile) : "";
        if (item.IsTheme)
        {
            // A theme is new values for the variables there are, so they go where apply and init put theirs.
            var themed = Theme.WithValues(theme, SharedCss.Variables(item.CssVars, "theme"), Colors("light"), Colors("dark"));
            if (themed != theme)
            {
                styles.UpdateFile(themeFile, themed);
            }
        }
        var sheet = SharedCss.Write(item.CssVars, item.Css, (name, selector) => Theme.Sets(theme, selector, name));
        if (sheet.Rules.Length == 0 && sheet.Imports.Count == 0 && sheet.Layers.Count == 0)
        {
            return;
        }
        var current = styles.Exists(SharedCss.File) ? styles.ReadText(SharedCss.File) : null;
        if (SharedCss.WithSection(current, addition.Key, sheet.Rules, overwrite) is { } updated)
        {
            styles.UpdateFile(SharedCss.File, updated);
        }
        else
        {
            Console.WriteLine($"  kept {addition.Address}'s CSS in {SharedCss.File} (--overwrite to replace)");
        }
        if (!styles.Exists(appFile))
        {
            Console.WriteLine($"  ! import {SharedCss.File} in your Tailwind stylesheet yourself (couldn't find {appFile})");
            return;
        }
        var app = styles.ReadText(appFile);
        var imported = SharedCss.WithImports(app, sheet.Imports, sheet.Layers);
        if (imported != app)
        {
            styles.UpdateFile(appFile, imported);
        }

        // A bold menu accent is the primary color (see Theme.Css), the theme's new one too, unless it has an accent of its own.
        List<(string Name, string Value)> Colors(string mode)
        {
            var values = SharedCss.Variables(item.CssVars, mode).ToList();
            var accent = values.Where(v => boldAccent && v.Name is "primary" or "primary-foreground")
                .Select(v => (Name: v.Name.Replace("primary", "accent", StringComparison.Ordinal), v.Value))
                .Where(v => !values.Exists(own => own.Name == v.Name)).ToList();
            return [.. values, .. accent];
        }
    }

    /// <summary>
    /// init's options with the settings of the bases it was given, for the ones not given as options. A project with a theme.css
    /// keeps it, so not the base color and menu accent then, which are said.
    /// </summary>
    private static Options WithBase(Options options, SharedConfig config, bool hasTheme)
    {
        if (hasTheme)
        {
            if ((config.BaseColor ?? config.MenuAccent) is not null)
            {
                Console.WriteLine("  Styles/theme.css exists, so its base color and menu accent stay. To start from the base's, delete it and Styles/Fonts first.");
            }
            config = config with { BaseColor = null, MenuAccent = null };
        }
        return options with
        {
            Style = options.Style ?? config.Style,
            IconLibrary = options.IconLibrary ?? config.IconLibrary,
            BaseColor = options.BaseColor ?? config.BaseColor,
            MenuColor = options.MenuColor ?? config.MenuColor,
            MenuAccent = options.MenuAccent ?? config.MenuAccent,
            Rtl = options.Rtl || config.Rtl == true,
        };
    }

    /// <summary>Says which settings of the bases the project doesn't have: they're a new project's, so add leaves them to init.</summary>
    private static void PrintBaseSettings(SharedPlan shared, JsonObject config)
    {
        foreach (var item in shared.Items)
        {
            if (item.Item.Config?.Differences(config) is { Count: > 0 } settings)
            {
                Console.WriteLine($"{item.Address} is made for {string.Join(", ", settings)}, and add doesn't change your {ConfigFile}. To change it: {Dnx.Command($"init {item.Address}")}");
            }
        }
    }

    private static void WriteSettings(Workspace workspace, SharedItem item)
    {
        if (item.EnvVars.Count == 0)
        {
            return;
        }
        var server = workspace.Host;
        if (workspace.IsLibraryAlone)
        {
            Console.WriteLine($"  ! add these to appsettings.Development.json in each app that uses {server.Name}: {Terminal.Clean(string.Join(", ", item.EnvVars.Keys))}");
            return;
        }
        // A standalone WebAssembly app reads its settings from wwwroot.
        var file = server.IsWebAssembly ? "wwwroot/appsettings.Development.json" : "appsettings.Development.json";
        if (SharedSettings.Add(server.Exists(file) ? server.ReadText(file) : null, item.EnvVars) is not { } settings)
        {
            Console.WriteLine($"  ! add these to {file} yourself (it has comments, which blazix would lose): {Terminal.Clean(string.Join(", ", item.EnvVars.Keys))}");
            return;
        }
        if (settings.Added.Count == 0)
        {
            return;
        }
        server.UpdateFile(file, settings.Json);
        if (server.Preview is null)
        {
            Console.WriteLine($"    with {Terminal.Clean(string.Join(", ", settings.Added))}");
        }
    }

    private static void PrintDocs(List<SharedAddition> items)
    {
        foreach (var item in items.Where(item => !string.IsNullOrWhiteSpace(item.Item.Docs)))
        {
            Console.WriteLine($"\n{item.Address} says:\n{Terminal.Clean(item.Item.Docs!.ReplaceLineEndings("\n"))}");
        }
    }

    private static void DiffShared(Upstream upstream, SharedPlan shared)
    {
        var target = SharedTargetOf(upstream.Workspace, upstream.Dir, upstream.Namespace, upstream.Rtl, upstream.Paths);
        foreach (var item in shared.Items)
        {
            var files = target.Files(item).Select(file => new FileCheck(file.Shown, file.Project.Exists(file.Relative)
                ? LineDiff.Compare(file.Project.ReadText(file.Relative), file.Content, $"{file.Shown} (yours)", $"{file.Shown} ({item.Address})")
                : null)).ToList();
            if (files.Count == 0)
            {
                Console.WriteLine($"{item.Address} has no files to compare. To see what adding it again would change:\n  {Dnx.Command($"add {item.Address} --diff")}");
                continue;
            }
            PrintDiffs(files);
            if (files.TrueForAll(file => file.Matches))
            {
                Console.WriteLine($"Your copy of {item.Address} matches the registry's: nothing to overwrite.");
            }
            else if (files.Exists(file => file.Differs))
            {
                Console.WriteLine($"\n- lines are yours and + lines are the registry's. To replace yours, run:\n  {Dnx.Command($"add {item.Address} --overwrite")}");
            }
        }
    }
}
