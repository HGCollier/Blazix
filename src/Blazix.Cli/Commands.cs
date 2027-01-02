using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Blazix.Cli.Registries;

namespace Blazix.Cli;

internal static partial class Commands
{
    public static string Usage { get; } = $$"""
        blazix — copy Blazix components into your Blazor project as source you own.

        Usage:
          blazix init --name <name> [--template server|webassembly|auto|standalone] [init's other options]
          blazix init [item...] [--project <path>] [--library <path>] [--dir Components/UI] [--preset <code>] [--style <name>] [--rtl] [--icon-library <name>]
                      [--skip-package] [--keep-bootstrap] [--base-color <name>] [--theme <name>] [--chart-color <name>] [--radius <name>]
                      [--font <name>] [--font-heading <name>] [--menu-accent subtle|bold] [--menu-color <name>] [--pointer]
          blazix apply <preset> [--only theme,font] [--yes] [--project <path>] [--skip-package]
          blazix preset decode <code> [--json]
          blazix preset resolve [--json] [--project <path>]
          blazix preset url <code>
          blazix preset open <code>
          blazix add <item...> | --all [--project <path>] [--overwrite] [--skip-package] [--path <folder>]
                     [--dry-run] [--diff [file]] [--view [file]]
          blazix diff [item...] [--project <path>]
          blazix list [--project <path>]
          blazix search [registry...] [--query <text>] [--type ui,block] [--limit 100] [--offset 0] [--json] [--project <path>]
          blazix view <item...> [--project <path>]
          blazix fonts [font...] [--project <path>]
          blazix info [--json] [--project <path>]
          blazix docs [item...] [--md | --json]
          blazix mcp [--project <path>]
          blazix mcp init [--client <name>] [--project <path>]
          blazix build [registry.json] [--output wwwroot/r]
          blazix registry add <@name | @name=url...> [--project <path>]
          blazix registry validate [registry.json | owner/repo]
          blazix migrate rtl [path] [--project <path>] [--yes]
          blazix migrate icons [path] [--from <name>] [--to <name>] [--yes] [--project <path>]
          blazix migrate base-color [--from <name>] [--to <name>] [--yes] [--project <path>]
          blazix migrate --list

        --name creates a Blazor app in a folder of that name, sets it up and adds the button. --template picks its kind, from
        dotnet new's: server (the default), webassembly, auto, or standalone (WebAssembly with no server). create is another
        name for init.

        --library puts the components and the theme in a Razor class library, which several apps can share: a project, its
        folder, or a new folder to create one in. Run init --library in each app, then add in any of them: components go in the
        library, and blocks' pages in the app. See https://blazix-ui.com/docs/class-library

        --preset gives init a preset's choices: a code from https://blazix-ui.com/create (shadcn's codes work too), the
        create page's URL, or a style's name (nova, vega, maia, lyra, mira, luma, sera, rhea), with the icons and fonts it
        comes with. An option given as well wins over the preset's choice.

        init takes items as well, and adds them once the project is set up: init acme/ui/base sets it up with the style, icons
        and colors of a registry's design system. An option given as well wins over the item's.

        apply gives a project a preset's look: it rewrites Styles/theme.css, and adds the components you've added again,
        overwriting them, in the preset's style, icons and menus. It confirms first (--yes skips that): commit or stash your
        changes before, so you can go back. --only theme rewrites theme.css's colors, radius and menu accent, and --only font
        its fonts, and leave the rest, the components too.

        preset decode lists what a code picks, preset resolve (or preset info) gives the code for the look your project has,
        preset url prints the create page's URL for a code, and preset open opens it in the browser.

        --style sets "style" in blazix.json: the look add gives the components, one of shadcn's styles. nova (the default),
        vega, maia, lyra, mira, luma, rhea, sera. Components you've already added keep theirs: add --overwrite restyles them.

        --menu-color sets "menuColor" in blazix.json: how add draws the components' menus, as shadcn's create picks it.
        default, inverted (dark menus, in a light app too), default-translucent or inverted-translucent
        (blurred, see-through menus).

        --rtl sets "rtl": true in blazix.json: components are copied with logical classes
        (ms-2, start-0, text-start), so they lay out right to left under dir="rtl".

        --icon-library sets "iconLibrary" in blazix.json: the icon set the components draw their icons from. init and add
        install its package (Blazix.Icons.Lucide, .Tabler, ...): lucide (the default), tabler, hugeicons, phosphor,
        remixicon, fontawesome.

        --base-color, --theme, --chart-color, --radius, --font, --font-heading, --menu-accent and --pointer pick the theme
        init writes into Styles/theme.css, as shadcn's create does: the grays (neutral, stone, zinc, mauve, olive, mist,
        taupe), the primary color (the base color's own, or amber, blue, cyan, emerald, fuchsia, green, indigo, lime, orange,
        pink, purple, red, rose, sky, teal, violet, yellow), the chart colors (the theme's, or one of those), the radius
        (default, none, small, medium, large), the body font and the titles' font (geist by default; see
        https://blazix-ui.com/docs/theming#fonts), whether highlighted menu items are subtle or bold (the primary color),
        and a pointer cursor on buttons. As on the create page, Lyra and Sera are square (radius none), Rhea has no large
        radius, and translucent menus take the subtle accent. init downloads the fonts from npm into wwwroot/fonts. It never
        overwrites an existing theme.css: apply --preset rewrites it, or delete it, and Styles/Fonts, to pick again.

        fonts installs fonts for your own styles, such as a typeset (https://blazix-ui.com/typeset), as init installs the
        theme's: into wwwroot/fonts, with their @font-face rules in Styles/Fonts/<font>.css for Styles/app.css to import.
        With no fonts, it lists them.

        --keep-bootstrap leaves the Bootstrap that dotnet new's Blazor templates link. init otherwise removes the link
        (Bootstrap's !important utilities override Tailwind's) and the template's app.css rules for Bootstrap's classes.

        --all adds every component, with the dependencies they need.

        --dry-run lists what add would write, and writes nothing. --diff shows the changes, and --view the files; both take part
        of a file's path to show only that one, so put them after the items. --path puts the items you name, not the ones they
        depend on, in another folder of the project, which blazix.json's "paths" records.

        add takes other people's items too, by address: a URL (https://acme.com/r/date-field.json), a file
        (./date-field.json), or a GitHub repository with a registry.json (acme/ui/date-field, or acme/ui/date-field#v1.0.0 for
        a branch, tag or commit). It writes their files without asking, as it does Blazix's own, and keeps yours unless you
        give --overwrite. Their code runs in your app, so add only what you trust.

        registry add gives a registry a name in blazix.json, so its items have short addresses: after
        registry add @acme=https://acme.com/r/{name}.json, add @acme/date-field fetches https://acme.com/r/date-field.json.
        A name on the public list (https://blazix-ui.com/docs/registry/directory) needs no URL, or registry add at all.
        {style} in the URL is the project's style. @blazix is Blazix's own. For a private registry, give it headers or params in
        blazix.json, with keys from environment variables: "Authorization": "Bearer ${ACME_TOKEN}". A private GitHub repository
        takes what 'gh auth login' stored, or GH_TOKEN. See https://blazix-ui.com/docs/registry/authentication
        With dnx, put -- before a command with an @: dnx {{Dnx.Tool}} -- add @acme/date-field

        search finds items by their names, titles and descriptions, in Blazix's own registry and the ones blazix.json names, or
        in the ones given: @acme, acme/ui for a GitHub repository, or the URL of a registry.json. What it lists is what add
        takes. --type narrows it to components (ui), blocks (block) and so on, and --json prints it for agents and scripts.

        view prints an item as JSON, with the code of its files, to read before you add it. It takes the addresses add does.

        build makes a registry of your own: it reads a registry.json and writes a JSON file for each item, for any static
        host. registry validate lists every problem in one, or in a GitHub repository's. See
        https://blazix-ui.com/docs/registry

        migrate icons moves the components' icons to another library, as shadcn's does. It asks for the libraries you don't
        give, and confirms before it writes (--yes skips that). It lists the icons with no equivalent in the new library and
        leaves them as they are. Copies from earlier versions draw their icons inline, as SVG: migrate icons leaves those as
        they are, and add --overwrite replaces a copy with one that uses <Icon>s.

        migrate base-color changes the grays in Styles/theme.css to another base color's, as shadcn's does. It asks and
        confirms as migrate icons does, and leaves the values you've changed, and a theme's own colors, as they are, listed.
        migrate --list lists the migrations.

        diff shows what add --overwrite would change before you run it. With no items, it says whether each component
        you've added still matches. With items, it shows the changes to their files: - lines are yours, + lines are blazix's.

        info shows the project as the CLI sees it: blazix.json, the components you've added, the icon set, the render
        modes and the paths of the files you'd edit. --json prints it for agents and scripts, even when there's no project.

        docs prints the URL of the docs page of each component (with its examples and API reference) or guide you name,
        and with no names, the guides. --md prints the pages themselves, as Markdown with each example's whole source.

        mcp is a Model Context Protocol server, which lets AI tools find Blazix's components and other registries' items, read
        their docs and add them. An AI tool starts it, not you: mcp init sets one up for the folder you run it in.
        --client: claude, cursor, vscode, codex, opencode.

        Run without installing:  dnx {{Dnx.Tool}} <command>
        """;

    private const string ConfigFile = "blazix.json";

    private static readonly JsonSerializerOptions ConfigJson = new() { WriteIndented = true };

    public static int Init(Options options, string version)
    {
        if (options.IsPreview)
        {
            throw new CliException("--dry-run, --diff and --view are add's: init has no preview");
        }
        if (options.All)
        {
            throw new CliException("--all is add's: run init without it, then 'blazix add --all'");
        }
        if (options.Name is not null)
        {
            return InitNew(options, version);
        }
        return options.Template is null
            ? SetUp(options, version)
            : throw new CliException("--template picks the kind of app to create: pass --name too");
    }

    /// <param name="isNew">Whether init just created the app, and says what's next itself.</param>
    private static int SetUp(Options options, string version, bool isNew = false)
    {
        var target = Project.Find(options.Project);
        if (options.Library is not null && target.IsSharedLibrary)
        {
            throw new CliException($"{target.Name} is a class library. --library is for an app that uses one: run init in the app, or pass --project <app>.");
        }
        var workspace = Workspace.Of(target);
        // A library that isn't there yet is created below, once everything is checked and downloaded.
        string? newLibrary = null;
        if (options.Library is { } given)
        {
            newLibrary = CheckLibrary(workspace, given, out var library);
            workspace = library is null ? workspace : Workspace.With(library, workspace.App, workspace.Host);
        }
        var settings = newLibrary is null ? workspace.Components.ReadConfig() : null;
        // A library has the components at its top, as shadcn's packages/ui does: Acme.UI.Components.Button.
        var inLibrary = newLibrary is not null || workspace.Components.IsSharedLibrary;
        var defaultDir = inLibrary ? "Components" : "Components/UI";
        var dir = (options.Dir ?? (string?)settings?["componentsDir"] ?? defaultDir).Replace('\\', '/').Trim('/');

        // 0. The preset, the style, the menus and the theme, checked, and the theme's fonts, downloaded, before init writes
        //    anything: theme.css is the app's, which init writes once and never overwrites (apply does). Running init again
        //    keeps the style and the menus unless options change them.
        options = WithPreset(options);
        // The items given with it, a design system say, are fetched and checked before anything is written too.
        var names = NamedRegistries(settings, options);
        if (settings is null
            && options.Items.Find(item => ItemAddress.Parse(item) is ItemAddress.Named { Registry: var name } && names.Listed.All(listed => listed.Name != name)) is { } named)
        {
            throw new CliException($"{named} is from a registry blazix can't find on the public list ({RegistryDirectory.Page}), and a new project has no {ConfigFile} to name it. "
                + "Give the item's URL, or its GitHub repository: init acme/ui/base");
        }
        var shared = options.Items.Count > 0 ? SharedPlan.Load(options.Items, Directory.GetCurrentDirectory(), names) : null;
        if (shared?.Config is { } baseConfig)
        {
            options = WithBase(options, baseConfig, newLibrary is null && workspace.Styles.Exists("Styles/theme.css"));
        }
        var style = Styles.Pick(options.Style ?? (string?)settings?["style"]);
        var menuColor = Styles.PickMenuColor(options.MenuColor ?? (string?)settings?["menuColor"]);
        ThemeChoices? theme = null;
        if (newLibrary is null && workspace.Styles.Exists("Styles/theme.css"))
        {
            if (Theme.Requested(options))
            {
                throw new CliException($"{workspace.Styles.OutputPrefix}Styles/theme.css exists, and init never overwrites it. For another theme, run apply --preset, which "
                    + "rewrites it, or delete it and Styles/Fonts, and run init again with the options.");
            }
        }
        else
        {
            theme = Theme.Resolve(options, style, menuColor);
        }
        var assetPath = newLibrary is null ? workspace.Styles.AssetPath : $"_content/{Path.GetFileNameWithoutExtension(newLibrary)}/";
        var fonts = theme is null ? [] : DownloadFonts(theme, assetPath);

        if (newLibrary is not null)
        {
            workspace = Workspace.With(Project.CreateLibrary(newLibrary, workspace.App), workspace.App, workspace.Host);
        }
        var (project, styles, app, host) = workspace;
        var ns = options.Dir is null && (string?)settings?["namespace"] is { } kept
            ? kept
            : project.RootNamespace + "." + string.Join('.', dir.Split('/').Select(Project.Identifier));
        Console.WriteLine($"Setting up {app.Name} (namespace {ns})");
        if (host != app)
        {
            Console.WriteLine($"  Tailwind runs in {host.Name}, the host that serves {app.Name}'s pages");
        }
        if (project.IsSharedLibrary)
        {
            // It's content by default, and publishing an app fails on two blazix.json, its own and the library's.
            project.KeepFromPublishing(ConfigFile);
        }
        if (workspace.IsShared)
        {
            Console.WriteLine($"  The components and the theme are in {project.Name}");
            app.AddProjectReference(project);
            app.AddToSolution(project);
        }

        // 1. Tailwind, in the project that serves the pages.
        if (!workspace.IsLibraryAlone)
        {
            SetUpTailwind(workspace, dir);
        }

        // 2. Styles: keep the existing wwwroot/app.css by moving it next to the Tailwind entry point.
        //    Vendor/ is third-party CSS (tw-animate-css and the variants), so it's
        //    replaced on every init; theme.css and app.css are the app's own and never overwritten.
        if (!workspace.IsLibraryAlone)
        {
            // With a Styles/app.css, init ran before, and wwwroot/app.css is what Tailwind compiled.
            if (!host.Exists("Styles/app.css"))
            {
                host.MoveIfExists("wwwroot/app.css", "Styles/site.css");
            }
            if (!options.KeepBootstrap)
            {
                // A Blazor Web App's app.css moved to Styles/site.css; a standalone WebAssembly app's is wwwroot/css/app.css,
                // which its index.html links and init leaves where it is.
                StripTemplateCss(host, "Styles/site.css");
                StripTemplateCss(host, "wwwroot/css/app.css");
            }
        }
        styles.WriteFile("Styles/Vendor/tw-animate.css", Registry.Read("Setup/Vendor/tw-animate.css"));
        styles.WriteFile("Styles/Vendor/variants.css", Registry.Read("Setup/Vendor/variants.css"));
        if (theme is null)
        {
            styles.WriteFile("Styles/theme.css", Registry.Read("Setup/theme.css"), overwrite: false);
        }
        else
        {
            WriteTheme(styles, theme, style, fonts);
        }
        WriteStylesheets(workspace);
        if (!workspace.IsLibraryAlone)
        {
            if (host.IsWebAssembly)
            {
                host.LinkStylesheetInIndexHtml("app.css");
            }
            if (!options.KeepBootstrap)
            {
                RemoveBootstrap(host);
            }
        }

        // 3. Usings. The primitives are a C# global using only: their enums (Side, Orientation...) work in pages,
        // and Razor matches tags against the copied components alone (DialogTitle is the styled one). The
        // components' @using comes with the first component (see Add): a using of a namespace with no types
        // fails the build (CS0234), so init doesn't write it into a project that has none yet.
        foreach (var each in workspace.Projects)
        {
            each.AddGlobalUsing("Blazix.Primitives");
        }

        // 4. The headless primitives package, pinned to this CLI's version. A library's apps get it through the library.
        if (!options.SkipPackage)
        {
            project.EnsurePackage("Blazix.Primitives", version);
        }

        // Running init again keeps the record of what's installed, right-to-left, and the icon library unless one is given.
        var rtl = options.Rtl || (bool?)settings?["rtl"] == true;
        var installed = settings?["installed"]?.DeepClone() as JsonObject ?? [];
        var iconLibrary = Icons.Library(options.IconLibrary ?? (string?)settings?["iconLibrary"]);
        if (inLibrary)
        {
            // As shadcn's init adds its utils. The namespace has types from the start, so every app can have its @using now:
            // add runs in one app, and the others wouldn't get it.
            foreach (var item in Registry.Resolve(["utils"]))
            {
                foreach (var file in item.Files)
                {
                    project.WriteFile($"{dir}/{file}", Render(file, ns, style, menuColor, iconLibrary, rtl, headingFont: false, out _), overwrite: false);
                }
                installed[item.Name] ??= version;
            }
        }
        var config = new JsonObject
        {
            ["namespace"] = ns, ["componentsDir"] = dir, ["version"] = version, ["style"] = style,
            ["rtl"] = rtl, ["iconLibrary"] = iconLibrary,
            // As shadcn's components.json keeps them: the base color and the menu accent of the theme init wrote.
            ["baseColor"] = theme?.BaseColor ?? (string?)settings?["baseColor"] ?? ThemeChoices.Default.BaseColor,
            ["menuAccent"] = theme?.MenuAccent ?? (string?)settings?["menuAccent"] ?? ThemeChoices.Default.MenuAccent,
            // As shadcn's: how add draws the components' menus.
            ["menuColor"] = menuColor,
            ["installed"] = installed,
        };
        foreach (var field in new[] { "registries", "paths" })
        {
            if (settings?[field] is { } value)
            {
                config[field] = value.DeepClone();
            }
        }
        WriteConfig(project, config);
        Console.WriteLine($"  wrote {project.OutputPrefix}{ConfigFile}");
        if (workspace.IsShared)
        {
            // The app's only says where the settings are, and which blocks it has.
            var own = app.ReadConfig();
            var appConfig = new JsonObject
            {
                ["library"] = app.RelativePathTo(project.FilePath),
                ["version"] = version,
                ["installed"] = own?["installed"]?.DeepClone() ?? new JsonObject(),
            };
            if (own?["paths"] is { } paths)
            {
                appConfig["paths"] = paths.DeepClone();
            }
            WriteConfig(app, appConfig);
            Console.WriteLine($"  wrote {ConfigFile}");
        }

        // The components draw their icons from the set's package: shadcn's init installs its icon library the same way.
        var package = Icons.Package(iconLibrary);
        if (!options.SkipPackage)
        {
            project.EnsurePackage(package, version);
        }
        if (ComponentSources(project, dir).Count > 0 || inLibrary)
        {
            // Running init in a project that already has components keeps their usings.
            AddComponentUsings(workspace, ns);
            AddIconUsings(workspace, dir, iconLibrary, usesIcons: inLibrary && !options.SkipPackage);
        }

        // A blazix.json without style is nova, the only style earlier versions copied.
        var previousStyle = settings is null ? null : Styles.Pick((string?)settings["style"]);
        if (previousStyle is not null && previousStyle != style && ComponentSources(project, dir).Count > 0)
        {
            Console.WriteLine($"  Components you've already added keep the {previousStyle} style. To restyle them: dnx {Dnx.Tool} add <item...> --overwrite");
        }

        // A blazix.json without iconLibrary is Lucide, which is what earlier versions drew with.
        var previousLibrary = settings is null ? null : Icons.Library((string?)settings["iconLibrary"]);
        if (previousLibrary is not null && previousLibrary != iconLibrary)
        {
            var sources = ComponentSources(project, dir);
            if (sources.Any(source => Icons.UsesLibrary(source, previousLibrary)))
            {
                Console.WriteLine($"  Icons you've already added keep their {previousLibrary} icons. To switch them: dnx {Dnx.Tool} migrate icons --from {previousLibrary} --to {iconLibrary}");
            }
            if (sources.Any(source => source.Contains("<svg", StringComparison.Ordinal)))
            {
                Console.WriteLine("  Copies that draw inline SVG stay as they are: add --overwrite replaces one with <Icon>s.");
            }
        }

        if (shared is not null)
        {
            AddItems(shared, names, options with { IconLibrary = null }, version, isInit: true);
        }
        if (isNew)
        {
            return 0;
        }
        if (workspace.IsLibraryAlone)
        {
            Console.WriteLine($"""

                Done. Next, in each app that shares {project.Name}:
                  dnx {Dnx.Tool} init --library {Path.GetFileName(project.Directory)}   (its path from where you run it)
                """);
            return 0;
        }
        var output = host == app ? "wwwroot/app.css" : $"{host.Name}'s wwwroot/app.css";
        var install = options.SkipPackage ? $" Add it with: dotnet add package {package} --version {version}" : "";
        Console.WriteLine($"""

            Done. Next:
              dnx {Dnx.Tool} add dropdown-menu
              dotnet watch

            {output} is now generated on build; you can add it to .gitignore.
            The components come in the {style} style{(menuColor == Styles.DefaultMenuColor ? "" : $" with {menuColor} menus")}, and draw their icons from {package} ({iconLibrary}).{install}
            """);
        if (workspace.IsShared)
        {
            Console.WriteLine($"""

                Components go in {project.Name}, with the theme, and blocks' pages in {app.Name}. To share them with another app,
                run init --library in that app too. See {DocsSite}/docs/class-library
                """);
        }
        if (host != app)
        {
            Console.WriteLine($"""

                The components are in {project.Name}, so pages on every render mode (Server, WebAssembly, Auto) can use them.
                Give the pages and components that use them a render mode, e.g. @rendermode InteractiveAuto:
                {host.Name}'s layouts render statically unless the app is interactive everywhere.
                See https://blazix-ui.com/docs/installation#render-modes
                """);
        }
        return 0;
    }

    /// <summary>
    /// Finds the library --library names: a project, its folder, or one to create, whose .csproj this returns. Throws when
    /// the app can't use it, before anything is written.
    /// </summary>
    private static string? CheckLibrary(Workspace workspace, string given, out Project? library)
    {
        library = null;
        var path = Path.GetFullPath(given);
        var isProjectFile = path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
        var folder = isProjectFile ? Path.GetDirectoryName(path)! : path;
        var projectFile = isProjectFile ? path : Path.Combine(path, Path.GetFileName(Path.TrimEndingDirectorySeparator(path)) + ".csproj");
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
        {
            if (Directory.GetFiles(folder, "*.csproj").Length == 0)
            {
                throw new CliException($"{given} isn't empty and has no .csproj, so blazix can't tell whether it's the library. Name an existing Razor class library, or a new folder for one.");
            }
            library = Project.Find(path);
            projectFile = library.FilePath;
            if (!library.IsRazorLibrary)
            {
                throw new CliException($"{library.Name} isn't a Razor class library (Microsoft.NET.Sdk.Razor), so it can't have the components");
            }
            if (!library.IsSharedLibrary)
            {
                throw new CliException($"{library.Name} compiles its own CSS (it has a Tailwind.targets), so its apps can't share its theme. "
                    + $"Delete its Tailwind.targets, the <Import> of it in {Path.GetFileName(library.FilePath)}, TailwindWatcher.cs and Styles/app.css, and run init again.");
            }
        }
        if (workspace.IsShared)
        {
            return string.Equals(Path.GetFullPath(projectFile), workspace.Components.FilePath, StringComparison.OrdinalIgnoreCase)
                ? null
                : throw new CliException($"{workspace.App.Name} already takes its components from {workspace.Components.Name}. For another library, delete its {ConfigFile} and the @import of {workspace.Components.Name}'s app.css in Styles/app.css first.");
        }
        if (workspace.App.ReadConfig() is { } own)
        {
            var added = AddedComponents(own);
            throw new CliException($"{workspace.App.Name} already has components and a theme of its own, which init doesn't move. To share them instead: "
                + $"delete {ConfigFile}, {(string?)own["componentsDir"]} and its @using in _Imports.razor, and {(workspace.Host == workspace.App ? "" : workspace.Host.Name + "/")}Styles/app.css, theme.css and Fonts, run init --library again"
                + (added.Count == 0 ? "." : $", then: add {string.Join(' ', added)}. Commit first: your edits to them have to be made again."));
        }
        return library is null ? projectFile : null;
    }

    /// <summary>
    /// Tailwind without Node: MSBuild targets and a dev-time watcher. The watcher is a hosted service, so it needs a server; a
    /// standalone WebAssembly app recompiles the CSS on each build instead.
    /// </summary>
    private static void SetUpTailwind(Workspace workspace, string dir)
    {
        var (project, _, app, host) = workspace;
        host.WriteFile("Tailwind.targets", Registry.Read("Setup/Tailwind.targets"));
        if (host.IsWebAssembly)
        {
            Console.WriteLine("  skipped TailwindWatcher (no server here): the CSS is recompiled on each build");
        }
        else
        {
            host.WriteFile("TailwindWatcher.cs", Registry.RewriteRootNamespace(Registry.Read("Setup/TailwindWatcher.cs"), host.RootNamespace));
        }
        var sources = new List<string>();
        var others = new List<string>();
        if (host != app)
        {
            var client = host.RelativePathTo(app.Directory);
            sources.AddRange([$"{client}/**/*.razor", $"{client}/Components/**/*.cs"]);
            others.Add(app.Name);
        }
        if (workspace.IsShared)
        {
            var library = host.RelativePathTo(project.Directory);
            sources.AddRange([$"{library}/**/*.razor", $"{library}/{dir.Split('/')[0]}/**/*.cs", $"{library}/Styles/**/*.css"]);
            others.Add(project.Name);
        }
        if (sources.Count > 0)
        {
            host.AddTailwindSources(sources, $"{string.Join("'s and ", others)}'s files, which Styles/app.css scans with @source: editing them rebuilds the CSS.");
        }
        host.AddImport("Tailwind.targets");
        if (!host.IsWebAssembly)
        {
            host.RegisterTailwindWatcher();
        }
    }

    /// <summary>
    /// Styles/app.css, Tailwind's entry point, unless there's one. A library has one too, which its apps import: the theme and
    /// what the components need, so CSS that add brings later reaches every app.
    /// </summary>
    private static void WriteStylesheets(Workspace workspace)
    {
        var (project, _, app, host) = workspace;
        const string theme = """
            @import "./Vendor/tw-animate.css";
            @import "./Vendor/variants.css";
            @import "./theme.css";
            """;
        if (project.IsSharedLibrary)
        {
            project.WriteFile("Styles/app.css", $"""
                /* Imported by the Styles/app.css of each app that uses {project.Name}, which Tailwind compiles there.
                   source(none): each app says which of its files to scan. */
                @import "tailwindcss" source(none);
                {theme}
                @source "..";
                @source not "../bin";
                @source not "../obj";

                """, overwrite: false);
        }
        if (workspace.IsLibraryAlone)
        {
            return;
        }
        var shared = workspace.IsShared ? $"@import \"../{host.RelativePathTo(project.Directory)}/Styles/app.css\";" : null;
        var imports = shared ?? $"""
            @import "tailwindcss" source("..");
            {theme}
            """;
        var clientSources = "";
        if (host != app)
        {
            var client = "../" + host.RelativePathTo(app.Directory);
            clientSources = $"""
                @source "{client}";
                @source not "{client}/bin";
                @source not "{client}/obj";

                """;
        }
        var existed = host.Exists("Styles/app.css");
        host.WriteFile("Styles/app.css", $"""
            /* Compiled by Tailwind.targets into wwwroot/app.css. Edit this file, not the output. */
            {imports}
            {(host.Exists("Styles/site.css") ? "@import \"./site.css\";\n" : "")}{(shared is null ? "" : "@source \"..\";\n")}{clientSources}@source not "../bin";
            @source not "../obj";

            """, overwrite: false);
        if (existed && shared is not null && !host.ReadText("Styles/app.css").Contains(shared, StringComparison.Ordinal))
        {
            Console.WriteLine($"  ! import the library's CSS in Styles/app.css yourself, instead of tailwindcss and the theme: {shared} (then @source \"..\"; for the app's files)");
        }
    }

    /// <summary>
    /// Takes the template's rules for Bootstrap's classes out of its app.css, if the file is the template's: the link color
    /// alone would turn the sidebar's links blue.
    /// </summary>
    private static void StripTemplateCss(Project styles, string relative)
    {
        var path = styles.FullPath(relative);
        if (!File.Exists(path))
        {
            return;
        }
        var css = File.ReadAllText(path);
        var removed = new List<string>();
        var stripped = Bootstrap.StripTemplateRules(css, removed);
        if (removed.Count == 0)
        {
            return;
        }
        File.WriteAllText(path, stripped);
        Console.WriteLine($"  removed the template's {removed.Count} rules for Bootstrap and the controls the components style from {relative}"
            + " (the link color, .btn-*, .form-*, the validation outlines, the font)");
    }

    /// <summary>The pages the templates link Bootstrap from: a Blazor Web App's <c>App.razor</c>, a standalone WebAssembly app's <c>index.html</c>.</summary>
    private static readonly string[] BootstrapPages = ["Components/App.razor", "App.razor", "wwwroot/index.html"];

    /// <summary>
    /// Removes the link to the Bootstrap stylesheet dotnet new's Blazor templates come with: its utilities (.border, .rounded,
    /// .shadow...) are !important and override Tailwind's. The template's NavMenu and MainLayout use its classes.
    /// </summary>
    private static void RemoveBootstrap(Project styles)
    {
        var removed = BootstrapPages
            .Where(page => Bootstrap.RemoveLink(styles.FullPath(page)))
            .ToList();
        if (removed.Count == 0)
        {
            return;
        }
        Console.WriteLine($"  removed the Bootstrap stylesheet's <link> from {string.Join(" and ", removed)}: its !important utilities override Tailwind's");
        Console.WriteLine($"    The template's layout (MainLayout, NavMenu) uses Bootstrap's classes: replace it with Sidebar (dnx {Dnx.Tool} add sidebar),");
        Console.WriteLine("    then delete wwwroot/lib/bootstrap. To keep Bootstrap, run init with --keep-bootstrap and add the <link> back.");
    }

    /// <summary>
    /// The projects whose Program.cs must register the services a component injects: the components project and,
    /// for a .Client, its host, which runs the same pages on the server (prerendering, Interactive Server and Auto).
    /// </summary>
    private static List<Project> ServiceProjects(Project project)
    {
        List<Project> projects = project.ProgramFile is null ? [] : [project];
        if (project.IsWebAssembly && project.Host() is { ProgramFile: not null } host)
        {
            projects.Add(host);
        }
        return projects;
    }

    /// <summary>
    /// The components' @using, in their project, the app and, for a .Client, its host: <c>App.razor</c> and the layouts can use them too.
    /// Only once there are components (see Init and Add).
    /// </summary>
    private static void AddComponentUsings(Workspace workspace, params string[] namespaces)
    {
        foreach (var project in workspace.Projects)
        {
            project.AddRazorUsings(namespaces);
        }
    }

    /// <summary>The @using of a block's parts, which are the app's: a library doesn't see them.</summary>
    private static void AddPartUsings(Workspace workspace, string ns)
    {
        foreach (var project in new[] { workspace.App, workspace.Host }.Distinct())
        {
            project.AddRazorUsings(ns);
        }
    }

    /// <summary>
    /// The icon set's @using (<c>Blazix.Icons</c> and, say, <c>Blazix.Icons.Lucide</c>), beside the components': pages draw
    /// <c>&lt;Icon Data="LucideIcons.Search" /&gt;</c> too. Only once a component draws the set's icons, so its package is
    /// referenced: a using of a namespace with no types fails the build (CS0234).
    /// </summary>
    private static void AddIconUsings(Workspace workspace, string dir, string library, bool usesIcons)
    {
        if (usesIcons || ComponentSources(workspace.Components, dir).Any(source => Icons.UsesLibrary(source, library)))
        {
            AddComponentUsings(workspace, "Blazix.Icons", Icons.Namespace(library));
        }
    }

    /// <summary>The project with blazix.json: the one given, or the .Client of the host given.</summary>
    private static Project ComponentsProject(Options options, bool quiet = false)
    {
        var project = Project.Find(options.Project, quiet);
        if (!File.Exists(Path.Combine(project.Directory, ConfigFile))
            && project.WebAssemblyClient() is { } client
            && File.Exists(Path.Combine(client.Directory, ConfigFile)))
        {
            return client;
        }
        return project;
    }

    /// <summary>The projects of the one with blazix.json, and the settings, which a shared library has. Throws when init hasn't run.</summary>
    private static (Workspace Workspace, JsonObject Config) Configured(Options options)
    {
        var workspace = Workspace.Of(ComponentsProject(options));
        return (workspace, workspace.Components.ReadConfig()
            ?? throw new CliException($"no {workspace.Components.OutputPrefix}{ConfigFile} found. Run 'blazix init' first."));
    }

    /// <summary>
    /// What's been added, as blazix.json's installed lists it. With a library, that's its components, then the app's blocks.
    /// </summary>
    private static JsonObject Installed(Workspace workspace)
    {
        var installed = workspace.Components.ReadConfig()?["installed"]?.DeepClone() as JsonObject ?? [];
        if (workspace.IsShared)
        {
            foreach (var (name, version) in workspace.App.ReadConfig()?["installed"] as JsonObject ?? [])
            {
                installed[name] = version?.DeepClone();
            }
        }
        return installed;
    }

    /// <summary>Records items added to a project in its blazix.json: another registry's by address, which replaces it at another version.</summary>
    /// <param name="paths">The folders add --path put items in: the project's are recorded too.</param>
    private static void RecordInstalled(Project project, IReadOnlyDictionary<(Project Project, string Item), string> paths, IEnumerable<(string Name, string Version)> added)
    {
        var config = project.ReadConfig()!;
        var installed = config["installed"] as JsonObject ?? [];
        foreach (var (name, version) in added)
        {
            foreach (var earlier in installed.Select(entry => entry.Key).Where(key => key != name && key.Split('#')[0] == name.Split('#')[0]).ToList())
            {
                installed.Remove(earlier);
            }
            installed[name] = version;
        }
        config["installed"] = installed;
        var own = paths.Where(entry => entry.Key.Project == project).ToList();
        if (own.Count > 0)
        {
            config["paths"] = new JsonObject(own.Select(entry => KeyValuePair.Create(entry.Key.Item, (JsonNode?)entry.Value)));
        }
        WriteConfig(project, config);
    }

    /// <summary>As shadcn's: a name from the public list means the same registry from now on, whatever becomes of the list.</summary>
    private static void RecordRegistries(Project project, RegistryNames names)
    {
        if (names.Listed.Count == 0)
        {
            return;
        }
        var config = project.ReadConfig()!;
        config["registries"] ??= new JsonObject();
        foreach (var registry in names.Listed)
        {
            config["registries"]![registry.Name] = registry.Url;
            if (project.Preview is null)
            {
                Console.WriteLine($"  added {registry.Name} to {project.OutputPrefix}{ConfigFile}, from the public list: {registry.Url}");
            }
        }
        WriteConfig(project, config);
    }

    public static int Add(Options options, string version)
    {
        if (options is { All: true, Items.Count: > 0 })
        {
            throw new CliException("--all adds every component, so name none: run 'blazix add --all' alone");
        }
        if (options.Items.Count == 0 && !options.All)
        {
            throw new CliException("say what to add, e.g. 'blazix add dropdown-menu' (see 'blazix list'), or every component: 'blazix add --all'");
        }

        if (options is { All: true, Path: not null })
        {
            throw new CliException("--path is for the items you name, so it doesn't go with --all");
        }

        // Other registries' items are fetched and checked before anything is written.
        var names = NamedRegistries(options);
        var shared = SharedPlan.Load(options.Items, Directory.GetCurrentDirectory(), names);
        if (shared.IsUniversal && !HasConfig(options))
        {
            return AddUniversal(shared, options);
        }
        return AddItems(shared, names, options, version, isInit: false);
    }

    /// <summary>Adds what was asked for to a project init has set up.</summary>
    private static int AddItems(SharedPlan shared, RegistryNames names, Options options, string version, bool isInit)
    {
        var (workspace, config) = Configured(options);
        var (project, styles, app, host) = workspace;
        var preview = options.IsPreview ? new Preview(app.Directory) : null;
        foreach (var each in workspace.Projects)
        {
            each.Preview = preview;
        }
        var ns = (string)config["namespace"]!;
        var dir = (string)config["componentsDir"]!;
        // Beside the app's own pages, when a library has the components.
        var partsBeside = workspace.PartsBeside(dir);
        var partsNamespace = PartsNamespace(app, partsBeside);
        var rtl = (bool?)config["rtl"] ?? false;
        var style = Styles.Pick((string?)config["style"]);
        var menuColor = Styles.PickMenuColor((string?)config["menuColor"]);
        var iconLibrary = Icons.Library((string?)config["iconLibrary"]);
        if (options.IconLibrary is { } requested && Icons.Library(requested) != iconLibrary)
        {
            throw new CliException($"this project's icons come from {iconLibrary} (blazix.json's iconLibrary), and add doesn't switch them. "
                + $"To switch to {requested}, run migrate icons --to {requested}: it swaps the icons of the components you've added and sets iconLibrary.");
        }

        // As shadcn's add --all: every component, by name, with the dependencies they need resolved in. Not the blocks,
        // which are pages: shadcn's --all adds its ui items only.
        var headingFont = Theme.HasHeadingFont(styles);
        var builtIns = options.All ? [.. Registry.All().Where(item => !item.IsBlock).Select(item => item.Name).Order()] : shared.BuiltIns;
        var plan = Registry.Resolve(builtIns);
        var target = SharedTargetOf(workspace, dir, ns, rtl, ItemPaths(workspace));
        if (options.Path is not null)
        {
            target = target with { Paths = MoveItems(target, partsBeside, options, shared) };
        }
        var sharedFiles = shared.Items.ToDictionary(item => item, target.Files);
        var sharedFonts = DownloadSharedFonts(shared, options, styles.AssetPath);
        var usesIcons = false;
        var pages = new List<string>();
        foreach (var item in plan)
        {
            var into = workspace.ProjectOf(item);
            foreach (var file in item.Files)
            {
                var content = Render(file, ns, style, menuColor, iconLibrary, rtl, headingFont, out var fileUsesIcons);
                usesIcons |= fileUsesIcons;
                var path = TargetPath(into, item.IsBlock ? partsBeside : dir, target.Paths, item, file);
                into.WriteFile(path, InNamespace(content, into, partsBeside, target.Paths, item, file), options.Overwrite);
                if (file == item.Page)
                {
                    pages.Add(path);
                }
            }
        }

        // The first component gives the namespace types, so its @using goes in now (see Init). A block's page reaches its
        // parts the same way: they're in the folder above componentsDir (Components/), a namespace of their own.
        if (plan.Count > 0)
        {
            AddComponentUsings(workspace, ns);
            if (plan.Any(i => i.IsBlock))
            {
                AddPartUsings(workspace, partsNamespace);
            }
        }
        foreach (var item in shared.Items)
        {
            pages.AddRange(WriteShared(target, item, sharedFiles[item], sharedFonts.GetValueOrDefault(item), (string?)config["menuAccent"] == "bold", options, version));
        }
        AddIconUsings(workspace, dir, iconLibrary, usesIcons);
        foreach (var page in pages)
        {
            WarnOnSameRoute(app, page);
        }

        if (!options.SkipPackage && plan.Any(i => i.UsesPrimitives))
        {
            project.EnsurePackage("Blazix.Primitives", version);
        }
        if (!options.SkipPackage && usesIcons)
        {
            project.EnsurePackage(Icons.Package(iconLibrary), version);
        }
        if (!options.SkipPackage)
        {
            foreach (var (into, package) in plan.SelectMany(i => i.Packages.Select(p => (workspace.ProjectOf(i), p))).Distinct())
            {
                var (id, packageVersion) = Registry.Package(package, version);
                into.EnsurePackage(id, packageVersion);
            }
        }

        // With a library, its blazix.json lists what's in it, and the app's what's in the app. An item can have files in both.
        foreach (var into in new[] { project, app }.Distinct())
        {
            RecordInstalled(into, target.Paths, plan.Where(i => workspace.ProjectOf(i) == into).Select(i => (i.Name, version))
                .Concat(shared.Items.Where(i => target.Projects(sharedFiles[i]).Contains(into)).Select(i => (i.Address + i.Suffix, i.Stamp))));
        }
        RecordRegistries(project, names);
        if (preview is not null)
        {
            if (!PrintPreview(preview, options))
            {
                return 0;
            }
        }
        else
        {
            Console.WriteLine($"\nAdded {string.Join(", ", plan.Select(i => i.Name).Concat(shared.Items.Select(i => i.Address)))}.");
        }

        // Services the components inject. A .Client's pages also run on its host, so both register them.
        var programs = ServiceProjects(app);
        foreach (var service in plan.SelectMany(i => i.Services).Concat(shared.Items.SelectMany(i => i.Item.Services)).Distinct())
        {
            SuggestService(workspace, programs, service);
        }
        if (workspace.IsLibraryAlone)
        {
            foreach (var page in pages)
            {
                Console.WriteLine($"{page} is in a class library: an app routes to it only with {project.Name} in its Router's AdditionalAssemblies. To put it in an app instead, run add there.");
            }
        }
        else
        {
            SuggestRenderMode(app, host, pages);
        }
        if (!isInit)
        {
            PrintBaseSettings(shared, config);
        }
        PrintDocs(shared.Items);
        if (options.IsPreview)
        {
            Preview.PrintNextSteps();
        }
        return 0;
    }

    /// <summary>Shows what add would write, as the options ask. Whether it was the summary, which the steps left to do go with.</summary>
    private static bool PrintPreview(Preview preview, Options options)
    {
        if (options.Diff is { } diff)
        {
            preview.PrintDiff(diff);
        }
        if (options.View is { } view)
        {
            preview.PrintFiles(view);
        }
        if (options.Diff is not null || options.View is not null)
        {
            return false;
        }
        preview.PrintSummary();
        return true;
    }

    /// <summary>
    /// blazix.json's paths: the folders add --path put items in, by the items' names. With a library, its blazix.json has the
    /// components', and the app's has its blocks'.
    /// </summary>
    private static Dictionary<(Project Project, string Item), string> ItemPaths(Workspace workspace) =>
        new[] { workspace.Components, workspace.App }.Distinct()
            .SelectMany(project => (project.ReadConfig()?["paths"] as JsonObject ?? []).Where(entry => entry.Value is not null)
                .Select(entry => (Key: (project, entry.Key), Path: (string)entry.Value!)))
            .ToDictionary(entry => entry.Key, entry => entry.Path);

    /// <summary>
    /// The items' folders with the ones named put in --path's, a folder of the project each goes in. Not what they depend on: a
    /// second copy of a component the app has wouldn't build, and one it doesn't have belongs where the next item looks for it.
    /// </summary>
    private static Dictionary<(Project Project, string Item), string> MoveItems(SharedTarget target, string partsBeside, Options options, SharedPlan shared)
    {
        var paths = target.Paths.ToDictionary();
        var named = options.Items.Select(name => ItemAddress.Parse(name).ToString()).ToHashSet();
        foreach (var item in Registry.Resolve(shared.BuiltIns).Where(item => named.Contains(item.Name)))
        {
            var project = target.Workspace.ProjectOf(item);
            Move(project, item.Name, item.Files.Select(file => (TargetPath(project, item.IsBlock ? partsBeside : target.Dir, target.Paths, item, file), file)));
        }
        foreach (var item in shared.Items.Where(item => named.Contains(item.Address)))
        {
            // A file with a target has a place of its own.
            var movable = item.Item.Files.Where(file => file.Target is null).ToArray();
            if (movable.Length == 0)
            {
                throw NothingToMove(item.Address);
            }
            foreach (var files in target.Files(item with { Item = item.Item with { Files = movable } }).Zip(movable).GroupBy(file => file.First.Project))
            {
                Move(files.Key, item.Key, files.Select(file => (file.First.Relative, file.Second.Path)));
            }
        }
        return paths;

        void Move(Project project, string key, IEnumerable<(string Now, string File)> files)
        {
            var path = FolderFor(project, options.Path!);
            var all = files.ToList();
            var moved = all.Select(file => Join(path, SharedItem.FileName(file.File))).ToList();
            var there = all.Select(file => file.Now).Where(file => project.Exists(file) && !moved.Contains(file)).ToList();
            if (there.Count > 0)
            {
                throw new CliException($"{key} is in the project already ({string.Join(", ", there)}), and two copies wouldn't build. Delete it first, then add it with --path");
            }
            paths[(project, key)] = path;
        }
    }

    /// <summary>--path from the project's folder. Throws for one that items can't go in.</summary>
    private static string FolderFor(Project project, string given)
    {
        var full = Path.GetFullPath(given.Replace('\\', '/'), project.Directory);
        var path = project.RelativePathTo(full);
        if (path.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(path))
        {
            throw new CliException($"--path {given} isn't in {project.Name}: give a folder of the project");
        }
        path = path == "." ? "" : path;
        if (path.Length > 0)
        {
            SafePath.Resolve(project.Directory, path);
        }
        if (Path.GetExtension(path) is ".razor" or ".cs" || File.Exists(full))
        {
            throw new CliException($"--path {given} is a file: give a folder, which the item's files go into");
        }
        // Razor applies an _Imports.razor to its own folder and the ones under it, and the components' usings are in this one.
        var imports = project.RelativePathTo(project.ImportsFile);
        var reach = Path.GetDirectoryName(imports)!.Replace('\\', '/');
        return reach.Length == 0 || path == reach || path.StartsWith(reach + "/", StringComparison.Ordinal)
            ? path
            : throw new CliException($"--path {given} is outside {reach}, where {imports} gives components their usings. Give a folder in {reach}, or move _Imports.razor to the project's folder first, so it reaches every folder");
    }

    private static CliException NothingToMove(string address) => new($"--path doesn't go with {address}: it has no files, or they say where they go");

    /// <summary>Says which Program.cs files don't register a service yet. A library's components need it in every app that has them.</summary>
    private static void SuggestService(Workspace workspace, List<Project> programs, string service)
    {
        var missing = programs.Where(p => !p.ProgramMentions(service)).Select(p => $"{p.Name}/Program.cs").ToList();
        if (workspace.Components.IsSharedLibrary)
        {
            missing.Add($"the Program.cs of each {(workspace.IsShared ? "other " : "")}app that uses {workspace.Components.Name}");
        }
        if (missing.Count > 0)
        {
            Console.WriteLine($"Register {service} for each user: add builder.Services.AddScoped<{service}>(); to {string.Join(" and ", missing)}.");
        }
    }

    private static SharedTarget SharedTargetOf(Workspace workspace, string dir, string ns, bool rtl, IReadOnlyDictionary<(Project Project, string Item), string> paths)
    {
        var beside = workspace.PartsBeside(dir);
        return new SharedTarget(workspace, dir, ns, PartsDirectory(dir), PartsDirectory(beside), PartsNamespace(workspace.App, beside), PagesDirectory(workspace.App, beside), rtl, paths);
    }

    /// <summary>
    /// Says when a block's page will render statically: in an app whose pages choose their own render mode, a page without
    /// one doesn't respond: a block's sidebar, menus, forms and charts would do nothing. A standalone WebAssembly app, or one
    /// whose Routes have a render mode, is interactive everywhere already.
    /// </summary>
    private static void SuggestRenderMode(Project project, Project server, List<string> pages)
    {
        var standalone = project.IsWebAssembly && server == project;
        if (standalone || GlobalRenderMode(server) is not null)
        {
            return;
        }
        var programText = string.Concat(new[] { project, server }.Select(p => p.ProgramFile).OfType<string>().Distinct().Select(File.ReadAllText));
        var serverMode = programText.Contains("AddInteractiveServerComponents", StringComparison.Ordinal);
        var webAssemblyMode = programText.Contains("AddInteractiveWebAssemblyComponents", StringComparison.Ordinal);
        var mode = (serverMode, webAssemblyMode) switch
        {
            (true, true) => "InteractiveAuto",
            (true, false) => "InteractiveServer",
            (false, true) => "InteractiveWebAssembly",
            _ => null,
        };
        var staticPages = pages.Where(page => project.Exists(page) && !project.ReadText(page).Contains("@rendermode", StringComparison.Ordinal)).ToList();
        if (staticPages.Count == 0)
        {
            return;
        }
        var which = string.Join(" and ", staticPages);
        Console.WriteLine(mode is null
            ? $"{which} will render statically: the app has no interactive render mode, so the page won't respond to input. See {DocsSite}/docs/installation#render-modes"
            : $"Give {which} a render mode, e.g. @rendermode {mode}: without one the page renders statically and won't respond to input. See {DocsSite}/docs/installation#render-modes");
    }

    /// <summary>
    /// Where a registry file ("Button/Button.razor") goes: its component's folder in componentsDir. A file that
    /// an earlier version copied straight into componentsDir stays there, so it isn't duplicated in a folder.
    /// </summary>
    private static string TargetPath(Project project, string dir, IReadOnlyDictionary<(Project Project, string Item), string> paths, RegistryItem item, string file)
    {
        if (paths.TryGetValue((project, item.Name), out var path))
        {
            return Join(path, Path.GetFileName(file));
        }
        if (item.IsBlock)
        {
            return file == item.Page
                ? $"{PagesDirectory(project, dir)}/{Path.GetFileName(file)}"
                : Join(PartsDirectory(dir), Path.GetFileName(file));
        }
        var flat = $"{dir}/{Path.GetFileName(file)}";
        return !project.Exists($"{dir}/{file}") && project.Exists(flat) ? flat : $"{dir}/{file}";
    }

    /// <summary>
    /// The file as it is where add --path put it: a block's parts take their folder's namespace, so in another folder they say
    /// the one pages look in.
    /// </summary>
    private static string InNamespace(string content, Project project, string dir, IReadOnlyDictionary<(Project Project, string Item), string> paths, RegistryItem item, string file) =>
        item.IsBlock && file != item.Page && paths.TryGetValue((project, item.Name), out var path) && path != PartsDirectory(dir)
            ? SharedCode.Move(file, content, null, "", PartsNamespace(project, dir))
            : content;

    /// <summary>
    /// Where a block's parts (LoginForm.razor) go: the folder componentsDir is in, as shadcn puts them in components/ beside
    /// components/ui. Components/UI gives Components/; a componentsDir at the project's root gives the root.
    /// </summary>
    private static string PartsDirectory(string dir) =>
        Path.GetDirectoryName(dir.Replace('\\', '/').TrimEnd('/'))?.Replace('\\', '/') ?? "";

    /// <summary>The Blazor templates' pages folders, in the order <see cref="PagesDirectory"/> tries them.</summary>
    private static readonly string[] PageFolders = ["Components/Pages", "Pages"];

    /// <summary>
    /// Where a block's page goes: the app's pages folder, as shadcn writes app/login/page.tsx. The Blazor templates have
    /// Components/Pages (a Web App) or Pages (a .Client, a standalone WebAssembly app); otherwise a Pages folder beside the parts.
    /// </summary>
    private static string PagesDirectory(Project project, string dir) =>
        PageFolders.FirstOrDefault(candidate => Directory.Exists(project.FullPath(candidate)))
        ?? Join(PartsDirectory(dir), "Pages");

    /// <summary>The namespace of the parts' folder: Razor gives a component without @namespace its folder's.</summary>
    private static string PartsNamespace(Project project, string dir) =>
        string.Join('.', new[] { project.RootNamespace }.Concat(PartsDirectory(dir).Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Project.Identifier)));

    private static string Join(string directory, string file) => directory.Length == 0 ? file : $"{directory}/{file}";

    /// <summary>
    /// Says when another page of the app answers the route a block's page just took (@page "/login"): Blazor fails on the
    /// first request to an ambiguous route. shadcn overwrites app/login/page.tsx; here the other page may be anywhere.
    /// </summary>
    private static void WarnOnSameRoute(Project project, string page)
    {
        if (!project.Exists(page) || RouteDirective().Match(project.ReadText(page)) is not { Success: true } route)
        {
            return;
        }
        var full = project.FullPath(page);
        var others = Directory.EnumerateFiles(project.Directory, "*.razor", SearchOption.AllDirectories)
            .Where(file => IsComponentSource(Path.GetRelativePath(project.Directory, file)) && !string.Equals(Path.GetFullPath(file), Path.GetFullPath(full), StringComparison.OrdinalIgnoreCase))
            .Where(file => RouteDirective().Matches(File.ReadAllText(file)).Any(m => string.Equals(m.Groups[1].Value, route.Groups[1].Value, StringComparison.OrdinalIgnoreCase)))
            .Select(project.RelativePathTo)
            .ToList();
        if (others.Count > 0)
        {
            Console.WriteLine($"{page} answers {route.Groups[1].Value}, as {string.Join(" and ", others)} does: change one's @page, or Blazor fails on that route.");
        }
    }

    [GeneratedRegex("""
        ^@page\s+"([^"]*)"
        """, RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RouteDirective();

    /// <summary>
    /// Self-hosts fonts for the app's own styles (the body, heading and code fonts of a typeset), the way init does the theme's:
    /// each font's files into wwwroot/fonts/&lt;name&gt; and its @font-face rules into Styles/Fonts/&lt;name&gt;.css. The
    /// app's Styles/app.css imports them, so they're its choice, as Fontsource's import is in shadcn's typeset. With no
    /// fonts, lists them.
    /// </summary>
    public static int InstallFonts(Options options)
    {
        if (options.Items.Count == 0)
        {
            foreach (var name in Fonts.Names)
            {
                var font = Fonts.Get(name);
                Console.WriteLine($"  {name,-20} {font.Title,-22} {font.Type}");
            }
            return 0;
        }

        var unknown = options.Items.Where(name => !Fonts.Names.Contains(name)).ToList();
        if (unknown.Count > 0)
        {
            throw new CliException($"unknown font{(unknown.Count == 1 ? "" : "s")} {string.Join(", ", unknown.Select(n => $"'{n}'"))}. "
                + $"Available: {string.Join(", ", Fonts.Names)}");
        }
        // An app's own styles, so into the app, even when a library has the theme's.
        var styles = Workspace.Of(Project.Find(options.Project)).Host;

        // Every font downloaded before any is written, as init does.
        var fonts = new List<(Font Font, Fonts.Files Files)>();
        using (var http = new HttpClient())
        {
            foreach (var font in options.Items.Distinct().Select(Fonts.Get))
            {
                Console.WriteLine($"  downloading {font.Title} ({font.Package} {font.Version})");
                fonts.Add((font, Fonts.Download(font, http, "import it in Styles/app.css", styles.AssetPath)));
            }
        }
        foreach (var (font, files) in fonts)
        {
            WriteFontFiles(styles, font, files);
        }

        var imports = string.Join("\n", fonts.Select(f => $"  @import \"./Fonts/{f.Font.Name}.css\";"));
        var families = string.Join("\n", fonts.Select(f => $"  {f.Font.Name}: {f.Font.Family}"));
        Console.WriteLine($"""

            Done. Import them in Styles/app.css, after the other imports:
            {imports}

            Their font families:
            {families}
            """);
        return 0;
    }

    public static int List(Options options)
    {
        // shadcn's list is its search, of the registries given.
        if (options.Items.Count > 0)
        {
            return Search(options);
        }
        JsonObject? installed = null;
        try
        {
            installed = Installed(Workspace.Of(ComponentsProject(options)));
        }
        catch (CliException)
        {
            // Listing works outside a project too.
        }

        // The components, then the blocks (pages made of them), as shadcn's registry lists its ui and its blocks apart.
        var items = Registry.All();
        foreach (var (heading, group) in new[] { ("Components", items.Where(i => !i.IsBlock)), ("Blocks", items.Where(i => i.IsBlock)) })
        {
            Console.WriteLine(heading == "Components" ? $"{heading}:" : $"\n{heading}:");
            foreach (var item in group)
            {
                var mark = installed?.ContainsKey(item.Name) == true ? "✓" : " ";
                Console.WriteLine($" {mark} {item.Name,-16} {item.Description}");
            }
        }
        return 0;
    }

    /// <summary>
    /// shadcn's diff: what <c>add --overwrite</c> would change, before you run it. With no items, whether each component
    /// you've added still matches this version's copy. With items, the changes to their files, and to their dependencies'
    /// (which add writes too), as unified diffs: <c>-</c> lines are yours, <c>+</c> lines are the version's.
    /// </summary>
    public static int Diff(Options options, string version)
    {
        var (workspace, config) = Configured(options);
        var upstream = new Upstream(workspace, (string)config["componentsDir"]!, (string)config["namespace"]!, Styles.Pick((string?)config["style"]),
            Styles.PickMenuColor((string?)config["menuColor"]), Icons.Library((string?)config["iconLibrary"]), (bool?)config["rtl"] ?? false,
            Theme.HasHeadingFont(workspace.Styles), ItemPaths(workspace), version);

        if (options.Items.Count > 0)
        {
            DiffItems(upstream, options);
        }
        else
        {
            DiffAdded(upstream, Installed(workspace));
        }
        return 0;
    }

    /// <summary>The changes to the named items' files, and their dependencies', as add --overwrite would write them.</summary>
    private static void DiffItems(Upstream upstream, Options options)
    {
        var shared = SharedPlan.Load(options.Items, Directory.GetCurrentDirectory(), NamedRegistries(options));
        if (shared.Items.Count > 0)
        {
            DiffShared(upstream, shared);
        }
        var names = shared.BuiltIns;
        if (names.Count == 0)
        {
            return;
        }
        var checks = Registry.Resolve(names).Select(item => CheckItem(upstream, item)).ToList();
        PrintDiffs([.. checks.SelectMany(check => check.Files)]);
        if (checks.Any(check => check.Differs))
        {
            Console.WriteLine($"\n- lines are yours and + lines are blazix {upstream.Version}'s. To replace yours with blazix's, run:\n"
                + $"  dnx {Dnx.Tool} add {string.Join(' ', names)} --overwrite");
        }
        else if (checks.All(check => check.Matches))
        {
            Console.WriteLine($"Your copies of {string.Join(", ", names)} match blazix {upstream.Version}: nothing to overwrite.");
        }
    }

    /// <summary>Each component added, and whether it still matches this version's copy. Names this version doesn't have are listed too.</summary>
    private static void DiffAdded(Upstream upstream, JsonObject installed)
    {
        var registry = Registry.All();
        var added = registry.Where(item => installed.ContainsKey(item.Name)).Select(item => CheckItem(upstream, item)).ToList();
        var unknown = installed.Select(entry => entry.Key).Where(name => registry.All(item => item.Name != name)).ToList();
        if (added.Count == 0 && unknown.Count == 0)
        {
            Console.WriteLine($"Nothing added yet. Add components with: dnx {Dnx.Tool} add <item>");
            return;
        }

        Console.WriteLine($"Your components, compared with blazix {upstream.Version}:\n");
        PrintSummary(added);
        foreach (var name in unknown)
        {
            // An address (acme/ui/date-field) is another registry's, which comparing would mean fetching.
            Console.WriteLine(name.Contains('/') || name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                ? $"  {name}: from another registry. Compare it with: {Dnx.Command($"diff {name}")}"
                : $"  {name,-16} not in blazix {upstream.Version}, so it can't be compared");
        }
        if (added.Any(check => !check.Matches))
        {
            Console.WriteLine($"\nSee a component's changes with: dnx {Dnx.Tool} diff <item>");
        }
        else if (added.Count > 0)
        {
            Console.WriteLine($"\nEverything you've added matches blazix {upstream.Version}: nothing to overwrite.");
        }
    }

    /// <summary>
    /// shadcn's migrate rtl: maps the classes of components copied before <c>"rtl": true</c>, then sets it so later
    /// adds come mapped. Run it once: a second run adds the <c>rtl:</c> classes again.
    /// </summary>
    public static int MigrateRtl(Options options)
    {
        var (workspace, config) = Configured(options);
        var project = workspace.Components;
        if ((bool?)config["rtl"] == true && options.Items.Count == 0 && !options.Yes)
        {
            throw new CliException($"{ConfigFile} already has \"rtl\": true: components added since then came mapped, and mapping one twice repeats its rtl: classes. Pass a path to migrate the ones that aren't mapped, or --yes to migrate them all.");
        }

        var (_, files) = MigrationFiles(workspace, config, options, "*.*");
        var changed = 0;
        foreach (var file in files)
        {
            var source = File.ReadAllText(file);
            var mapped = Rtl.Transform(file, source);
            if (mapped == source)
            {
                continue;
            }
            File.WriteAllText(file, mapped);
            changed++;
            Console.WriteLine($"  migrated {Path.GetRelativePath(project.Directory, file)}");
        }

        config["rtl"] = true;
        WriteConfig(project, config);
        Console.WriteLine($"\nMigrated {changed} of {files.Length} file(s) and set \"rtl\": true in {project.OutputPrefix}{ConfigFile}.");
        PrintOtherApps(workspace, options, "migrate rtl <path>");
        var review = files.Select(Path.GetFileName).Where(f => Rtl.ManualReview.Contains(f)).ToList();
        if (review.Count > 0)
        {
            Console.WriteLine($"Check these by hand, see https://blazix-ui.com/docs/rtl: {string.Join(", ", review)}");
        }
        return 0;
    }

    /// <summary>
    /// shadcn's migrate icons: moves the components' icons from one icon library to another, then sets <c>iconLibrary</c> so
    /// later adds match. It asks for the libraries it isn't given, and confirms before it writes, as shadcn's does. Inline SVG
    /// icons, from copies made before icons came from packages, become <c>&lt;Icon&gt;</c>s. An icon with no equivalent in the
    /// new library is listed and left as it is. A path migrates just those files and leaves blazix.json alone.
    /// </summary>
    public static int MigrateIcons(Options options, string version)
    {
        var (workspace, config) = Configured(options);
        var project = workspace.Components;
        var current = Icons.Library((string?)config["iconLibrary"]);

        var (root, files) = MigrationFiles(workspace, config, options, "*.razor");

        // The libraries are asked for when they aren't given, as shadcn asks. The library to migrate from defaults to the current
        // one; the library to migrate to has no default, since the icons have to move somewhere.
        var from = options.From is { } given
            ? Icons.Library(given)
            : AskName("Which icon library would you like to migrate from?", Icons.Libraries, current, Icons.Library) ?? current;
        var to = options.To is { } target
            ? Icons.Library(target)
            : AskName("Which icon library would you like to migrate to?", Icons.Libraries, null, Icons.Library)
            ?? throw new CliException($"say which icon library to migrate to, e.g. --to tabler. Available: {string.Join(", ", Icons.Libraries)}");
        if (from == to)
        {
            throw new CliException("cannot migrate to the same icon library: choose a different one. To replace a copy that draws inline SVG, add --overwrite.");
        }

        var shown = options.Items.Count > 0
            ? options.Items[0]
            : Path.GetRelativePath(project.Directory, root).Replace(Path.DirectorySeparatorChar, '/');
        var question = $"We will migrate {files.Length} file(s) in {shown} from {from} to {to}.";
        if (!options.Yes && !Confirm($"{question} Continue?"))
        {
            Console.WriteLine("Migration cancelled.");
            return 0;
        }

        var skipped = new List<Icons.Skipped>();
        int swapped = 0, changed = 0;
        foreach (var file in files)
        {
            var relative = Path.GetRelativePath(project.Directory, file).Replace(Path.DirectorySeparatorChar, '/');
            try
            {
                var source = File.ReadAllText(file);
                var migrated = Icons.Migrate(source, from, to, skipped, out var fileSwapped);
                swapped += fileSwapped;
                if (migrated != source)
                {
                    File.WriteAllText(file, migrated);
                    changed++;
                    Console.WriteLine($"  migrated {relative} ({fileSwapped} icon(s))");
                }
            }
            catch (CliException ex)
            {
                Console.WriteLine($"  left {relative} as it is: {ex.Message}");
            }
        }

        if (options.Items.Count == 0)
        {
            config["iconLibrary"] = to;
            WriteConfig(project, config);
        }
        if (swapped > 0)
        {
            // Pages that draw the new set's icons need its @using too; the old set's stays for the icons left as they were.
            AddComponentUsings(workspace, "Blazix.Icons", Icons.Namespace(to));
        }
        if (!options.SkipPackage && swapped > 0)
        {
            project.EnsurePackage(Icons.Package(to), version);
        }

        Console.WriteLine();
        Console.WriteLine(swapped == 0
            ? $"Nothing to migrate: no {from} icons in these files."
            : $"Migrated {swapped} icon(s) in {changed} of {files.Length} file(s) from {from} to {to}.");
        if (options.Items.Count == 0)
        {
            Console.WriteLine($"Set \"iconLibrary\": \"{to}\" in {project.OutputPrefix}{ConfigFile}.");
            PrintOtherApps(workspace, options, $"migrate icons <path> --from {from} --to {to}");
        }

        // Listed by name, as shadcn lists them: the icons of the library migrated from that the new one has no equivalent for.
        var listed = skipped.DistinctBy(item => item.Icon).ToList();
        if (listed.Count == 0)
        {
            return 0;
        }
        Console.WriteLine($"Skipped {listed.Count} icon(s). These were left untouched:");
        foreach (var item in listed)
        {
            Console.WriteLine($"  - {item.Icon}: {item.Reason}");
        }
        return 0;
    }

    private static readonly (string Name, string Description)[] Migrations =
    [
        ("icons", "move your components' icons to another icon library"),
        ("base-color", "change your theme's base color"),
        ("rtl", "make your components right-to-left ready"),
    ];

    /// <summary>shadcn's migrate --list, which migrate alone prints too.</summary>
    public static int ListMigrations()
    {
        Console.WriteLine("Migrations:");
        foreach (var (name, description) in Migrations)
        {
            Console.WriteLine($"  {name,-12} {description}");
        }
        return 0;
    }

    public static int UnknownMigration(string name) =>
        throw new CliException($"unknown migration '{name}'. Available: {string.Join(", ", Migrations.Select(m => m.Name))}");

    /// <summary>A library's migration covers its components and this app's blocks: the other apps' blocks are theirs.</summary>
    private static void PrintOtherApps(Workspace workspace, Options options, string command)
    {
        if (workspace.Components.IsSharedLibrary && options.Items.Count == 0)
        {
            Console.WriteLine($"This didn't touch the {(workspace.IsShared ? "other " : "")}apps that use {workspace.Components.Name}. For the blocks in one, run there: dnx {Dnx.Tool} {command}");
        }
    }

    /// <summary>
    /// shadcn's migrate base-color: changes the values Styles/theme.css has from one base color to another's, then sets
    /// <c>baseColor</c>. It asks for the color it isn't given, and confirms before it writes, as migrate icons does. A value
    /// that isn't the old base color's (a theme's, or an edit) is listed and left as it is.
    /// </summary>
    public static int MigrateBaseColor(Options options)
    {
        const string themeFile = "Styles/theme.css";
        if (options.Items.Count > 0)
        {
            throw new CliException($"migrate base-color takes no path: it changes {themeFile}");
        }
        var (workspace, config) = Configured(options);
        var styles = workspace.Styles;
        if (!styles.Exists(themeFile))
        {
            throw new CliException($"{styles.Name} has no {themeFile}, where init writes the theme. Run 'blazix init' first.");
        }

        var from = Theme.PickBaseColor(options.From ?? (string?)config["baseColor"] ?? ThemeChoices.Default.BaseColor);
        var to = options.To is { } target
            ? Theme.PickBaseColor(target)
            : AskName("Which base color would you like to migrate to?", Theme.BaseColorNames, null, Theme.PickBaseColor)
            ?? throw new CliException($"say which base color to migrate to, e.g. --to stone. Available: {string.Join(", ", Theme.BaseColorNames)}");
        if (from == to)
        {
            throw new CliException($"cannot migrate to the same base color ({from}): choose a different one, or give the one your theme has now with --from");
        }
        if (!options.Yes && !Confirm($"We will migrate {themeFile} from {from} to {to}. Continue?"))
        {
            Console.WriteLine("Migration cancelled.");
            return 0;
        }

        var css = styles.ReadText(themeFile);
        var change = Theme.WithBaseColor(css, from, to, boldAccent: (string?)config["menuAccent"] == "bold");
        if (change.Changed == 0 && change.Skipped.Count > 0)
        {
            Console.WriteLine($"Nothing to migrate: {themeFile} has none of {from}'s values that {to} changes. If they're another base color's, name it with --from.");
            return 0;
        }
        if (change.Stylesheet != css)
        {
            styles.WriteFile(themeFile, change.Stylesheet);
        }
        config["baseColor"] = to;
        WriteConfig(workspace.Components, config);

        Console.WriteLine($"\nMigrated {Count(change.Changed, "value")} from {from} to {to}, and set \"baseColor\": \"{to}\" in {workspace.Components.OutputPrefix}{ConfigFile}.");
        if (change.Skipped.Count > 0)
        {
            var variables = change.Skipped.GroupBy(variable => variable.Name).ToList();
            Console.WriteLine($"Skipped {Count(variables.Count, "variable")} without {from}'s value. These were left untouched:");
            foreach (var variable in variables)
            {
                Console.WriteLine($"  - --{variable.Key} in {string.Join(" and ", variable.Select(v => v.Selector))}");
            }
        }
        return 0;
    }

    /// <summary>
    /// The files a migration covers, and the file or folder they're in: the path given, or the components' folder, with the
    /// copies outside it. A project without components yet has none, and the migration still changes its settings, as shadcn's does.
    /// </summary>
    private static (string Root, string[] Files) MigrationFiles(Workspace workspace, JsonObject config, Options options, string pattern)
    {
        var root = options.Items.Count > 0
            ? Path.GetFullPath(options.Items[0], workspace.App.Directory)
            : Path.Combine(workspace.Components.Directory, (string)config["componentsDir"]!);
        if (File.Exists(root))
        {
            return (root, [root]);
        }
        if (!Directory.Exists(root) && options.Items.Count > 0)
        {
            throw new CliException($"not found: {root}");
        }
        var inRoot = Directory.Exists(root) ? Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories).Where(IsComponentSource) : [];
        return (root, [.. inRoot.Concat(BlockCopies(workspace, config, options)).Distinct(StringComparer.OrdinalIgnoreCase)]);
    }

    /// <summary>
    /// The copies of the blocks added (blazix.json's installed), and of components add --path put elsewhere, that are still
    /// where add put them, outside componentsDir: the migrations cover them too, unless they were given a path.
    /// </summary>
    private static IEnumerable<string> BlockCopies(Workspace workspace, JsonObject config, Options options)
    {
        if (options.Items.Count > 0)
        {
            return [];
        }
        var beside = workspace.PartsBeside((string)config["componentsDir"]!);
        var installed = Installed(workspace);
        var paths = ItemPaths(workspace);
        return Registry.All()
            .Where(item => (item.IsBlock || paths.ContainsKey((workspace.Components, item.Name))) && installed.ContainsKey(item.Name))
            .Select(item => (Item: item, Project: workspace.ProjectOf(item)))
            .SelectMany(entry => entry.Item.Files
                .Select(file => TargetPath(entry.Project, entry.Item.IsBlock ? beside : (string)config["componentsDir"]!, paths, entry.Item, file))
                .Where(entry.Project.Exists)
                .Select(entry.Project.FullPath));
    }

    /// <summary>
    /// Asks for one of the names: they're numbered, and a number or a name answers. Enter takes
    /// <paramref name="defaultName"/>, or gives no answer when there is none. Null when there is no answer, including when
    /// the input has ended, so no answer is made up. <paramref name="pick"/> checks a name.
    /// </summary>
    private static string? AskName(string question, IEnumerable<string> choices, string? defaultName, Func<string, string> pick)
    {
        var names = choices.ToList();
        Console.WriteLine(question);
        for (var i = 0; i < names.Count; i++)
        {
            Console.WriteLine($"  {i + 1}. {names[i]}");
        }
        var prompt = defaultName is null ? "Enter a number or a name: " : $"Enter a number or a name [{defaultName}]: ";
        Console.Write(prompt);
        var answer = ReadAnswer();
        if (answer is null)
        {
            Console.WriteLine();
            return null;
        }
        if (answer.Length == 0)
        {
            return defaultName;
        }
        return int.TryParse(answer, out var number) && number >= 1 && number <= names.Count
            ? names[number - 1]
            : pick(answer);
    }

    /// <summary>Asks a yes-or-no question, where Enter says yes. When the input has ended, the answer is no.</summary>
    private static bool Confirm(string question)
    {
        Console.Write($"{question} [Y/n] ");
        var answer = ReadAnswer()?.ToLowerInvariant();
        if (answer is not null)
        {
            return answer is "" or "y" or "yes";
        }
        Console.WriteLine();
        return false;
    }

    /// <summary>
    /// The next line of input, trimmed, or null when the input has ended. Windows PowerShell writes a byte-order mark before
    /// the first line it pipes in, so that is dropped too.
    /// </summary>
    private static string? ReadAnswer() => Console.ReadLine()?.Trim().TrimStart('﻿').Trim();

    /// <summary>
    /// Copies the registry's components as <c>add</c> would, with the default icon library (Lucide, as <c>&lt;Icon&gt;</c>
    /// elements of Blazix.Icons.Lucide) and, when <paramref name="rtl"/>, <c>"rtl": true</c>, in another namespace. The docs
    /// build renders its RTL examples from the RTL copy, the examples of the pages shadcn shows in rhea from a rhea copy,
    /// and the rest from the nova copy, as its installation steps: an IconPlaceholder there would show a placeholder that
    /// only <c>add</c> replaces. Fails the docs build on a bad IconPlaceholder. The classes are
    /// <paramref name="style"/>'s, nova's by default.
    /// </summary>
    public static int RegistryCopy(string from, string to, string ns, bool rtl, string style = Styles.Default)
    {
        // Blocks are whole pages, which only the nova copy keeps, for the blocks pages: another copy's would have the same
        // routes.
        var blocks = !rtl && style == Styles.Default;
        var sources = Directory.EnumerateFiles(from, "*.*", SearchOption.AllDirectories)
            .Where(f => IsComponentSource(f) && (blocks || !Path.GetRelativePath(from, f).Replace('\\', '/').StartsWith("Blocks/", StringComparison.Ordinal)))
            .ToList();
        var problems = sources.SelectMany(f => Icons.Check(Path.GetRelativePath(from, f), File.ReadAllText(f))).ToList();
        if (problems.Count > 0)
        {
            throw new CliException("the components' icons:\n  " + string.Join("\n  ", problems));
        }
        foreach (var file in sources)
        {
            var relative = Path.GetRelativePath(from, file);
            // As add copies them into a project init sets up now, whose theme has a heading font.
            var source = Theme.ResolveFontMarkers(Styles.Inline(File.ReadAllText(file), style), headingFont: true);
            var content = Icons.Transform(relative, Registry.RewriteComponentNamespace(source, ns), Icons.Default, out _);
            if (rtl)
            {
                content = Rtl.Transform(relative, content);
            }
            var target = Path.Combine(to, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (!File.Exists(target) || File.ReadAllText(target) != content)
            {
                File.WriteAllText(target, content);
            }
        }
        return 0;
    }

    /// <summary>
    /// Writes every style's rules for the markers, which the docs' create page has Tailwind compile for its preview: that
    /// renders the registry's own components, which keep the markers, as shadcn's renders its base registry. Its classes
    /// are the ones <c>add</c> writes, from the same maps.
    /// </summary>
    public static int StyleCss(string to)
    {
        var content = Styles.PreviewCss();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(to))!);
        if (!File.Exists(to) || File.ReadAllText(to) != content)
        {
            File.WriteAllText(to, content);
        }
        return 0;
    }

    /// <summary>What add writes into a project: where each registry file goes, and how it's rendered there.</summary>
    private sealed record Upstream(
        Workspace Workspace, string Dir, string Namespace, string Style, string MenuColor, string IconLibrary, bool Rtl, bool HeadingFont,
        IReadOnlyDictionary<(Project Project, string Item), string> Paths, string Version);

    /// <summary>A registry item, and how each of its files compares with the project's copy.</summary>
    private sealed record ItemCheck(RegistryItem Item, List<FileCheck> Files)
    {
        public bool Matches => Files.All(file => file.Matches);
        public bool Differs => Files.Any(file => file.Differs);
    }

    /// <param name="Relative">The file's path in the project.</param>
    /// <param name="Changes">How the project's copy differs from the upstream one; null when there is no copy.</param>
    private sealed record FileCheck(string Relative, LineDiff.Changes? Changes)
    {
        public bool Matches => Changes is { IsEmpty: true };
        public bool Differs => Changes is { IsEmpty: false };
    }

    private static ItemCheck CheckItem(Upstream upstream, RegistryItem item) =>
        new(item, [.. item.Files.Select(file => CheckFile(upstream, item, file))]);

    private static FileCheck CheckFile(Upstream upstream, RegistryItem item, string file)
    {
        var project = upstream.Workspace.ProjectOf(item);
        var dir = item.IsBlock ? upstream.Workspace.PartsBeside(upstream.Dir) : upstream.Dir;
        var relative = TargetPath(project, dir, upstream.Paths, item, file);
        var shown = project.OutputPrefix + relative;
        if (!project.Exists(relative))
        {
            return new FileCheck(shown, null);
        }
        var content = Render(file, upstream.Namespace, upstream.Style, upstream.MenuColor, upstream.IconLibrary, upstream.Rtl, upstream.HeadingFont, out _);
        content = InNamespace(content, project, dir, upstream.Paths, item, file);
        return new FileCheck(shown, LineDiff.Compare(project.ReadText(relative), content,
            $"{shown} (yours)", $"{shown} (blazix {upstream.Version})"));
    }

    private static void PrintSummary(List<ItemCheck> checks)
    {
        foreach (var check in checks)
        {
            Console.WriteLine($"  {check.Item.Name,-16} {(check.Matches ? "up to date" : "changed")}");
            foreach (var file in check.Files.Where(f => !f.Matches))
            {
                var change = file.Changes is { } changes ? $"+{changes.Added} -{changes.Removed}" : "missing";
                Console.WriteLine($"    {file.Relative,-40} {change}");
            }
        }
    }

    private static void PrintDiffs(List<FileCheck> files)
    {
        foreach (var file in files)
        {
            if (file.Changes is null)
            {
                Console.WriteLine($"{file.Relative} isn't in your project: add would create it.");
            }
            else if (!file.Changes.IsEmpty)
            {
                foreach (var line in file.Changes.Unified)
                {
                    Console.WriteLine(line);
                }
            }
        }
    }

    /// <summary>The text of each .razor file in <paramref name="dir"/>, where the components are.</summary>
    private static List<string> ComponentSources(Project project, string dir)
    {
        var root = Path.Combine(project.Directory, dir);
        return Directory.Exists(root)
            ? [.. Directory.EnumerateFiles(root, "*.razor", SearchOption.AllDirectories).Select(File.ReadAllText)]
            : [];
    }

    /// <summary>
    /// The registry's file as add writes it: in the app's namespace, with its icons drawn from the set and, when
    /// <paramref name="rtl"/>, its classes mapped, and its titles in the heading font when the theme has one (see
    /// <see cref="Theme.HasHeadingFont"/>). <paramref name="usesIcons"/> says whether it had any icons.
    /// </summary>
    private static string Render(string file, string ns, string style, string menuColor, string iconLibrary, bool rtl, bool headingFont, out bool usesIcons)
    {
        var source = Theme.ResolveFontMarkers(Styles.Inline(Registry.Read("Components/" + file), style, menuColor), headingFont);
        var content = Icons.Transform(file, Registry.RewriteComponentNamespace(source, ns), iconLibrary, out usesIcons);
        return rtl ? Rtl.Transform(file, content) : content;
    }

    private static bool IsComponentSource(string file) =>
        Path.GetExtension(file) is ".razor" or ".cs" && !file.Replace(Path.DirectorySeparatorChar, '/').Split('/').Any(p => p is "bin" or "obj");

    private static void WriteConfig(Project project, JsonObject config)
    {
        var text = config.ToJsonString(ConfigJson) + "\n";
        if (project.Preview is not null)
        {
            project.UpdateFile(ConfigFile, text);
            return;
        }
        File.WriteAllText(project.FullPath(ConfigFile), text);
    }
}
