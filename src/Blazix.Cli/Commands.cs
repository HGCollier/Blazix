using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Blazix.Cli.Registries;

namespace Blazix.Cli;

internal static partial class Commands
{
    public const string Usage = """
        blazix — copy Blazix components into your Blazor project as source you own.

        Usage:
          blazix init [item...] [--project <path>] [--dir Components/UI] [--preset <code>] [--style <name>] [--rtl] [--icon-library <name>]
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
        With dnx, put -- before a command with an @: dnx Blazix.Cli -- add @acme/date-field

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

        Run without installing:  dnx Blazix.Cli <command>
        """;

    private const string ConfigFile = "blazix.json";

    private static readonly JsonSerializerOptions ConfigJson = new() { WriteIndented = true };

    public static int Init(Options options, string version)
    {
        if (options.IsPreview)
        {
            throw new CliException("--dry-run, --diff and --view are add's: init has no preview");
        }
        var target = Project.Find(options.Project);
        var (project, styles) = Layout(target);
        var dir = (options.Dir ?? "Components/UI").Replace('\\', '/').Trim('/');
        var ns = project.RootNamespace + "." + string.Join('.', dir.Split('/').Select(Project.Identifier));
        Console.WriteLine($"Setting up {project.Name} (namespace {ns})");
        if (styles != project)
        {
            Console.WriteLine($"  Tailwind runs in {styles.Name}, the host that serves {project.Name}'s pages");
        }

        // 0. The preset, the style, the menus and the theme, checked, and the theme's fonts, downloaded, before init writes
        //    anything: theme.css is the app's, which init writes once and never overwrites (apply does). Running init again
        //    keeps the style and the menus unless options change them.
        options = WithPreset(options);
        // The items given with it, a design system say, are fetched and checked before anything is written too.
        var names = NamedRegistries(options);
        if (!File.Exists(Path.Combine(project.Directory, ConfigFile))
            && options.Items.Find(item => ItemAddress.Parse(item) is ItemAddress.Named { Registry: var name } && names.Listed.All(listed => listed.Name != name)) is { } named)
        {
            throw new CliException($"{named} is from a registry blazix can't find on the public list ({RegistryDirectory.Page}), and a new project has no {ConfigFile} to name it. "
                + "Give the item's URL, or its GitHub repository: init acme/ui/base");
        }
        var shared = options.Items.Count > 0 ? SharedPlan.Load(options.Items, Directory.GetCurrentDirectory(), names) : null;
        if (shared?.Config is { } baseConfig)
        {
            options = WithBase(options, baseConfig, styles.Exists("Styles/theme.css"));
        }
        var configPath = Path.Combine(project.Directory, ConfigFile);
        var existing = File.Exists(configPath) ? JsonNode.Parse(File.ReadAllText(configPath)) : null;
        var style = Styles.Pick(options.Style ?? (string?)existing?["style"]);
        var menuColor = Styles.PickMenuColor(options.MenuColor ?? (string?)existing?["menuColor"]);
        ThemeChoices? theme = null;
        var fonts = new List<(Font Font, Fonts.Files Files)>();
        if (styles.Exists("Styles/theme.css"))
        {
            if (Theme.Requested(options))
            {
                throw new CliException("Styles/theme.css exists, and init never overwrites it. For another theme, run apply --preset, which "
                    + "rewrites it, or delete it and Styles/Fonts, and run init again with the options.");
            }
        }
        else
        {
            theme = Theme.Resolve(options, style, menuColor);
            fonts = DownloadFonts(theme);
        }

        // 1. Tailwind without Node: MSBuild targets + dev-time watcher. The watcher is a hosted service,
        //    so it needs a server; a standalone WebAssembly app recompiles the CSS on each build instead.
        styles.WriteFile("Tailwind.targets", Registry.Read("Setup/Tailwind.targets"));
        if (styles.IsWebAssembly)
        {
            Console.WriteLine("  skipped TailwindWatcher (no server here): the CSS is recompiled on each build");
        }
        else
        {
            styles.WriteFile("TailwindWatcher.cs", Registry.RewriteRootNamespace(Registry.Read("Setup/TailwindWatcher.cs"), styles.RootNamespace));
        }
        if (styles != project)
        {
            var client = styles.RelativePathTo(project.Directory);
            styles.AddProperty("TailwindSources", $"{client}/**/*.razor;{client}/Components/**/*.cs",
                $"{project.Name}'s files, which Styles/app.css scans with @source: editing them rebuilds the CSS.");
        }
        styles.AddImport("Tailwind.targets");
        if (!styles.IsWebAssembly)
        {
            styles.RegisterTailwindWatcher();
        }

        // 2. Styles: keep the existing wwwroot/app.css by moving it next to the Tailwind entry point.
        //    Vendor/ is third-party CSS (tw-animate-css and the variants), so it's
        //    replaced on every init; theme.css and app.css are the app's own and never overwritten.
        var siteCss = styles.MoveIfExists("wwwroot/app.css", "Styles/site.css");
        if (!options.KeepBootstrap)
        {
            // A Blazor Web App's app.css moved to Styles/site.css; a standalone WebAssembly app's is wwwroot/css/app.css,
            // which its index.html links and init leaves where it is.
            StripTemplateCss(styles, "Styles/site.css");
            StripTemplateCss(styles, "wwwroot/css/app.css");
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
        var clientSources = "";
        if (styles != project)
        {
            var client = "../" + styles.RelativePathTo(project.Directory);
            clientSources = $"""
                @source "{client}";
                @source not "{client}/bin";
                @source not "{client}/obj";

                """;
        }
        styles.WriteFile("Styles/app.css", $"""
            /* Compiled by Tailwind.targets into wwwroot/app.css. Edit this file, not the output. */
            @import "tailwindcss" source("..");
            @import "./Vendor/tw-animate.css";
            @import "./Vendor/variants.css";
            @import "./theme.css";
            {(siteCss || styles.Exists("Styles/site.css") ? "@import \"./site.css\";\n" : "")}{clientSources}@source not "../bin";
            @source not "../obj";

            """, overwrite: false);
        if (styles.IsWebAssembly)
        {
            styles.LinkStylesheetInIndexHtml("app.css");
        }

        if (!options.KeepBootstrap)
        {
            RemoveBootstrap(styles);
        }

        // 3. Usings. The primitives are a C# global using only: their enums (Side, Orientation...) work in pages,
        // and Razor matches tags against the copied components alone (DialogTitle is the styled one). The
        // components' @using comes with the first component (see Add): a using of a namespace with no types
        // fails the build (CS0234), so init doesn't write it into a project that has none yet.
        project.AddGlobalUsing("Blazix.Primitives");
        if (styles != project)
        {
            styles.AddGlobalUsing("Blazix.Primitives");
        }

        // 4. The headless primitives package, pinned to this CLI's version.
        if (!options.SkipPackage)
        {
            project.EnsurePackage("Blazix.Primitives", version);
        }

        // Running init again keeps the record of what's installed, and the icon library unless one is given.
        var installed = existing?["installed"]?.DeepClone();
        var iconLibrary = Icons.Library(options.IconLibrary ?? (string?)existing?["iconLibrary"]);
        var config = new JsonObject
        {
            ["namespace"] = ns, ["componentsDir"] = dir, ["version"] = version, ["style"] = style, ["rtl"] = options.Rtl, ["iconLibrary"] = iconLibrary,
            // As shadcn's components.json keeps them: the base color and the menu accent of the theme init wrote.
            ["baseColor"] = theme?.BaseColor ?? (string?)existing?["baseColor"] ?? ThemeChoices.Default.BaseColor,
            ["menuAccent"] = theme?.MenuAccent ?? (string?)existing?["menuAccent"] ?? ThemeChoices.Default.MenuAccent,
            // As shadcn's: how add draws the components' menus.
            ["menuColor"] = menuColor,
            ["installed"] = installed ?? new JsonObject(),
        };
        if (existing?["registries"] is { } registries)
        {
            config["registries"] = registries.DeepClone();
        }
        if (existing?["paths"] is { } paths)
        {
            config["paths"] = paths.DeepClone();
        }
        WriteConfig(configPath, config);
        Console.WriteLine($"  wrote {ConfigFile}");
        if (ComponentSources(project, dir).Count > 0)
        {
            // Running init in a project that already has components keeps their usings.
            AddComponentUsings(project, styles, ns);
            AddIconUsings(project, styles, dir, iconLibrary, usesIcons: false);
        }

        // The components draw their icons from the set's package: shadcn's init installs its icon library the same way.
        var package = Icons.Package(iconLibrary);
        if (!options.SkipPackage)
        {
            project.EnsurePackage(package, version);
        }

        // A blazix.json without style is nova, the only style earlier versions copied.
        var previousStyle = existing is null ? null : Styles.Pick((string?)existing["style"]);
        if (previousStyle is not null && previousStyle != style && ComponentSources(project, dir).Count > 0)
        {
            Console.WriteLine($"  Components you've already added keep the {previousStyle} style. To restyle them: dnx Blazix.Cli add <item...> --overwrite");
        }

        // A blazix.json without iconLibrary is Lucide, which is what earlier versions drew with.
        var previousLibrary = existing is null ? null : Icons.Library((string?)existing["iconLibrary"]);
        if (previousLibrary is not null && previousLibrary != iconLibrary)
        {
            var sources = ComponentSources(project, dir);
            if (sources.Any(source => Icons.UsesLibrary(source, previousLibrary)))
            {
                Console.WriteLine($"  Icons you've already added keep their {previousLibrary} icons. To switch them: dnx Blazix.Cli migrate icons --from {previousLibrary} --to {iconLibrary}");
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

        var output = styles == project ? "wwwroot/app.css" : $"{styles.Name}'s wwwroot/app.css";
        var install = options.SkipPackage ? $" Add it with: dotnet add package {package}" : "";
        Console.WriteLine($"""

            Done. Next:
              dnx Blazix.Cli add dropdown-menu
              dotnet watch

            {output} is now generated on build; you can add it to .gitignore.
            The components come in the {style} style{(menuColor == Styles.DefaultMenuColor ? "" : $" with {menuColor} menus")}, and draw their icons from {package} ({iconLibrary}).{install}
            """);
        if (styles != project)
        {
            Console.WriteLine($"""

                The components are in {project.Name}, so pages on every render mode (Server, WebAssembly, Auto) can use them.
                Give the pages and components that use them a render mode, e.g. @rendermode InteractiveAuto:
                {styles.Name}'s layouts render statically unless the app is interactive everywhere.
                See https://blazix-ui.com/docs/installation#render-modes
                """);
        }
        return 0;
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
        Console.WriteLine("    The template's layout (MainLayout, NavMenu) uses Bootstrap's classes: replace it with Sidebar (dnx Blazix.Cli add sidebar),");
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
    /// Where the components go, and where Tailwind runs. A Blazor Web App with a .Client project keeps the
    /// components in the client, so pages on every render mode can use them, and Tailwind in the server host,
    /// which serves the CSS and can run the watcher. Either project can be the one init was pointed at.
    /// </summary>
    private static (Project Components, Project Styles) Layout(Project target)
    {
        if (target.IsWebAssembly)
        {
            return (target, target.Host() ?? target);
        }
        return target.WebAssemblyClient() is { } client ? (client, target) : (target, target);
    }

    /// <summary>
    /// The components' @using, in their project and, for a .Client, its host: <c>App.razor</c> and the layouts can use them too.
    /// Only once there are components (see Init and Add).
    /// </summary>
    private static void AddComponentUsings(Project components, Project styles, params string[] namespaces)
    {
        components.AddRazorUsings(namespaces);
        if (styles != components)
        {
            styles.AddRazorUsings(namespaces);
        }
    }

    /// <summary>
    /// The icon set's @using (<c>Blazix.Icons</c> and, say, <c>Blazix.Icons.Lucide</c>), beside the components': pages draw
    /// <c>&lt;Icon Data="LucideIcons.Search" /&gt;</c> too. Only once a component draws the set's icons, so its package is
    /// referenced: a using of a namespace with no types fails the build (CS0234).
    /// </summary>
    private static void AddIconUsings(Project components, Project styles, string dir, string library, bool usesIcons)
    {
        if (usesIcons || ComponentSources(components, dir).Any(source => Icons.UsesLibrary(source, library)))
        {
            AddComponentUsings(components, styles, "Blazix.Icons", Icons.Namespace(library));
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
        var project = ComponentsProject(options);
        var configPath = Path.Combine(project.Directory, ConfigFile);
        if (!File.Exists(configPath))
        {
            throw new CliException($"no {ConfigFile} found. Run 'blazix init' first.");
        }
        if (options.IsPreview)
        {
            project.Preview = new Preview(project.Directory);
        }

        var config = JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
        var ns = (string)config["namespace"]!;
        var dir = (string)config["componentsDir"]!;
        var installed = config["installed"] as JsonObject ?? [];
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
        var headingFont = Theme.HasHeadingFont(Layout(project).Styles);
        var builtIns = options.All ? [.. Registry.All().Where(item => !item.IsBlock).Select(item => item.Name).Order()] : shared.BuiltIns;
        var plan = Registry.Resolve(builtIns);
        var target = new SharedTarget(project, Layout(project).Styles, dir, ns, PartsDirectory(dir), PartsNamespace(project, dir), PagesDirectory(project, dir), rtl, ItemPaths(config));
        if (options.Path is not null)
        {
            target = target with { Paths = MoveItems(target, options, shared) };
            config["paths"] = new JsonObject(target.Paths.Select(entry => KeyValuePair.Create(entry.Key, (JsonNode?)entry.Value)));
        }
        var sharedFiles = shared.Items.ToDictionary(item => item, target.Files);
        var sharedFonts = DownloadSharedFonts(shared, options);
        var usesIcons = false;
        var pages = new List<string>();
        foreach (var item in plan)
        {
            foreach (var file in item.Files)
            {
                var content = Render(file, ns, style, menuColor, iconLibrary, rtl, headingFont, out var fileUsesIcons);
                usesIcons |= fileUsesIcons;
                var path = TargetPath(project, dir, target.Paths, item, file);
                project.WriteFile(path, InNamespace(content, project, dir, target.Paths, item, file), options.Overwrite);
                if (file == item.Page)
                {
                    pages.Add(path);
                }
            }
            installed[item.Name] = version;
        }

        // The first component gives the namespace types, so its @using goes in now (see Init). A block's page reaches its
        // parts the same way: they're in the folder above componentsDir (Components/), a namespace of their own.
        var (_, styles) = Layout(project);
        if (plan.Count > 0)
        {
            AddComponentUsings(project, styles, plan.Any(i => i.IsBlock) ? [ns, PartsNamespace(project, dir)] : [ns]);
        }
        foreach (var item in shared.Items)
        {
            pages.AddRange(WriteShared(target, item, sharedFiles[item], sharedFonts.GetValueOrDefault(item), (string?)config["menuAccent"] == "bold", options, version));
            foreach (var earlier in installed.Select(entry => entry.Key).Where(item.IsSameItem).ToList())
            {
                installed.Remove(earlier);
            }
            installed[item.Address] = item.Stamp;
        }
        AddIconUsings(project, styles, dir, iconLibrary, usesIcons);
        foreach (var page in pages)
        {
            WarnOnSameRoute(project, page);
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
            foreach (var (id, packageVersion) in plan.SelectMany(i => i.Packages).Distinct().Select(p => Registry.Package(p, version)))
            {
                project.EnsurePackage(id, packageVersion);
            }
        }

        config["installed"] = installed;
        // As shadcn's: a name from the public list means the same registry from now on, whatever becomes of the list.
        foreach (var registry in names.Listed)
        {
            config["registries"] ??= new JsonObject();
            config["registries"]![registry.Name] = registry.Url;
            if (project.Preview is null)
            {
                Console.WriteLine($"  added {registry.Name} to {ConfigFile}, from the public list: {registry.Url}");
            }
        }
        if (project.Preview is { } preview)
        {
            preview.Write(configPath, ConfigText(config), overwrite: true, merged: true);
            if (!PrintPreview(preview, options))
            {
                return 0;
            }
        }
        else
        {
            WriteConfig(configPath, config);
            Console.WriteLine($"\nAdded {string.Join(", ", plan.Select(i => i.Name).Concat(shared.Items.Select(i => i.Address)))}.");
        }

        // Services the components inject. A .Client's pages also run on its host, so both register them.
        var programs = ServiceProjects(project);
        foreach (var service in plan.SelectMany(i => i.Services).Concat(shared.Items.SelectMany(i => i.Item.Services)).Distinct())
        {
            var missing = programs.Where(p => !p.ProgramMentions(service)).Select(p => $"{p.Name}/Program.cs").ToList();
            if (missing.Count > 0)
            {
                Console.WriteLine($"Register {service} for each user: add builder.Services.AddScoped<{service}>(); to {string.Join(" and ", missing)}.");
            }
        }
        SuggestRenderMode(project, styles, pages);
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

    /// <summary>blazix.json's paths: the folders add --path put items in, by the items' names.</summary>
    private static Dictionary<string, string> ItemPaths(JsonObject config) =>
        (config["paths"] as JsonObject ?? []).Where(entry => entry.Value is not null).ToDictionary(entry => entry.Key, entry => (string)entry.Value!);

    /// <summary>
    /// The items' folders with the ones named put in --path's. Not what they depend on: a second copy of a component the app has
    /// wouldn't build, and one it doesn't have belongs where the next item looks for it.
    /// </summary>
    private static Dictionary<string, string> MoveItems(SharedTarget target, Options options, SharedPlan shared)
    {
        var project = target.Project;
        var full = Path.GetFullPath(options.Path!.Replace('\\', '/'), project.Directory);
        var path = project.RelativePathTo(full);
        if (path.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(path))
        {
            throw new CliException($"--path {options.Path} isn't in {project.Name}: give a folder of the project");
        }
        path = path == "." ? "" : path;
        if (path.Length > 0)
        {
            SafePath.Resolve(project.Directory, path);
        }
        if (Path.GetExtension(path) is ".razor" or ".cs" || File.Exists(full))
        {
            throw new CliException($"--path {options.Path} is a file: give a folder, which the item's files go into");
        }
        // Razor applies an _Imports.razor to its own folder and the ones under it, and the components' usings are in this one.
        var imports = project.RelativePathTo(project.ImportsFile);
        var reach = Path.GetDirectoryName(imports)!.Replace('\\', '/');
        if (reach.Length > 0 && path != reach && !path.StartsWith(reach + "/", StringComparison.Ordinal))
        {
            throw new CliException($"--path {options.Path} is outside {reach}, where {imports} gives components their usings. Give a folder in {reach}, or move _Imports.razor to the project's folder first, so it reaches every folder");
        }

        var paths = target.Paths.ToDictionary();
        var named = options.Items.Select(name => ItemAddress.Parse(name).ToString()).ToHashSet();
        foreach (var item in Registry.Resolve(shared.BuiltIns).Where(item => named.Contains(item.Name)))
        {
            Move(item.Name, item.Files.Select(file => TargetPath(project, target.Dir, target.Paths, item, file)), item.Files);
        }
        foreach (var item in shared.Items.Where(item => named.Contains(item.Address)))
        {
            // A file with a target has a place of its own.
            var movable = item.Item.Files.Where(file => file.Target is null).ToArray();
            if (movable.Length == 0)
            {
                throw NothingToMove(item.Address);
            }
            Move(item.Key, target.Files(item with { Item = item.Item with { Files = movable } }).Select(file => file.Relative), movable.Select(file => file.Path));
        }
        return paths;

        void Move(string key, IEnumerable<string> now, IEnumerable<string> files)
        {
            var moved = files.Select(file => Join(path, SharedItem.FileName(file))).ToList();
            var there = now.Where(file => project.Exists(file) && !moved.Contains(file)).ToList();
            if (there.Count > 0)
            {
                throw new CliException($"{key} is in the project already ({string.Join(", ", there)}), and two copies wouldn't build. Delete it first, then add it with --path");
            }
            paths[key] = path;
        }
    }

    private static CliException NothingToMove(string address) => new($"--path doesn't go with {address}: it has no files, or they say where they go");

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
    private static string TargetPath(Project project, string dir, IReadOnlyDictionary<string, string> paths, RegistryItem item, string file)
    {
        if (paths.TryGetValue(item.Name, out var path))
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
    private static string InNamespace(string content, Project project, string dir, IReadOnlyDictionary<string, string> paths, RegistryItem item, string file) =>
        item.IsBlock && file != item.Page && paths.TryGetValue(item.Name, out var path) && path != PartsDirectory(dir)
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
        var (_, styles) = Layout(Project.Find(options.Project));

        // Every font downloaded before any is written, as init does.
        var fonts = new List<(Font Font, Fonts.Files Files)>();
        using (var http = new HttpClient())
        {
            foreach (var font in options.Items.Distinct().Select(Fonts.Get))
            {
                Console.WriteLine($"  downloading {font.Title} ({font.Package} {font.Version})");
                fonts.Add((font, Fonts.Download(font, http, "import it in Styles/app.css")));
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
            var project = ComponentsProject(options);
            var configPath = Path.Combine(project.Directory, ConfigFile);
            if (File.Exists(configPath))
            {
                installed = JsonNode.Parse(File.ReadAllText(configPath))?["installed"] as JsonObject;
            }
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
        var project = ComponentsProject(options);
        var configPath = Path.Combine(project.Directory, ConfigFile);
        if (!File.Exists(configPath))
        {
            throw new CliException($"no {ConfigFile} found. Run 'blazix init' first.");
        }
        var config = JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
        var upstream = new Upstream(project, (string)config["componentsDir"]!, (string)config["namespace"]!, Styles.Pick((string?)config["style"]),
            Styles.PickMenuColor((string?)config["menuColor"]), Icons.Library((string?)config["iconLibrary"]), (bool?)config["rtl"] ?? false,
            Theme.HasHeadingFont(Layout(project).Styles), ItemPaths(config), version);

        if (options.Items.Count > 0)
        {
            DiffItems(upstream, options);
        }
        else
        {
            DiffAdded(upstream, config["installed"] as JsonObject ?? []);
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
                + $"  dnx Blazix.Cli add {string.Join(' ', names)} --overwrite");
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
            Console.WriteLine("Nothing added yet. Add components with: dnx Blazix.Cli add <item>");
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
            Console.WriteLine("\nSee a component's changes with: dnx Blazix.Cli diff <item>");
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
        var project = ComponentsProject(options);
        var configPath = Path.Combine(project.Directory, ConfigFile);
        if (!File.Exists(configPath))
        {
            throw new CliException($"no {ConfigFile} found. Run 'blazix init' first.");
        }
        var config = JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
        if ((bool?)config["rtl"] == true && options.Items.Count == 0 && !options.Yes)
        {
            throw new CliException($"{ConfigFile} already has \"rtl\": true, so your components came mapped. Pass a path to migrate other files, or --yes to map them again.");
        }

        var root = options.Items.Count > 0
            ? Path.GetFullPath(options.Items[0], project.Directory)
            : Path.Combine(project.Directory, (string)config["componentsDir"]!);
        if (!File.Exists(root) && !Directory.Exists(root))
        {
            throw new CliException($"not found: {root}");
        }
        string[] files = File.Exists(root)
            ? [root]
            : [.. Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories).Where(IsComponentSource)
                .Concat(BlockCopies(project, config, options)).Distinct(StringComparer.OrdinalIgnoreCase)];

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
        WriteConfig(configPath, config);
        Console.WriteLine($"\nMigrated {changed} of {files.Length} file(s) and set \"rtl\": true in {ConfigFile}.");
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
        var project = ComponentsProject(options);
        var configPath = Path.Combine(project.Directory, ConfigFile);
        if (!File.Exists(configPath))
        {
            throw new CliException($"no {ConfigFile} found. Run 'blazix init' first.");
        }
        var config = JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
        var current = Icons.Library((string?)config["iconLibrary"]);

        var root = options.Items.Count > 0
            ? Path.GetFullPath(options.Items[0], project.Directory)
            : Path.Combine(project.Directory, (string)config["componentsDir"]!);
        if (!File.Exists(root) && !Directory.Exists(root))
        {
            throw new CliException($"not found: {root}");
        }
        string[] files = File.Exists(root)
            ? [root]
            : [.. Directory.EnumerateFiles(root, "*.razor", SearchOption.AllDirectories).Where(IsComponentSource)
                .Concat(BlockCopies(project, config, options)).Distinct(StringComparer.OrdinalIgnoreCase)];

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
            WriteConfig(configPath, config);
        }
        if (swapped > 0)
        {
            // Pages that draw the new set's icons need its @using too; the old set's stays for the icons left as they were.
            var (_, styles) = Layout(project);
            AddComponentUsings(project, styles, "Blazix.Icons", Icons.Namespace(to));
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
            Console.WriteLine($"Set \"iconLibrary\": \"{to}\" in {ConfigFile}.");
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
        var project = ComponentsProject(options);
        var configPath = Path.Combine(project.Directory, ConfigFile);
        if (!File.Exists(configPath))
        {
            throw new CliException($"no {ConfigFile} found. Run 'blazix init' first.");
        }
        var config = JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
        var (_, styles) = Layout(project);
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
        WriteConfig(configPath, config);

        Console.WriteLine($"\nMigrated {Count(change.Changed, "value")} from {from} to {to}, and set \"baseColor\": \"{to}\" in {ConfigFile}.");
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
    /// The copies of the blocks added (blazix.json's installed), and of components add --path put elsewhere, that are still
    /// where add put them, outside componentsDir: the migrations cover them too, unless they were given a path.
    /// </summary>
    private static IEnumerable<string> BlockCopies(Project project, JsonObject config, Options options)
    {
        if (options.Items.Count > 0)
        {
            return [];
        }
        var dir = (string)config["componentsDir"]!;
        var installed = config["installed"] as JsonObject ?? [];
        var paths = ItemPaths(config);
        return Registry.All()
            .Where(item => (item.IsBlock || paths.ContainsKey(item.Name)) && installed.ContainsKey(item.Name))
            .SelectMany(item => item.Files.Select(file => TargetPath(project, dir, paths, item, file)))
            .Where(project.Exists)
            .Select(project.FullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase);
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
        Project Project, string Dir, string Namespace, string Style, string MenuColor, string IconLibrary, bool Rtl, bool HeadingFont,
        IReadOnlyDictionary<string, string> Paths, string Version);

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
        var relative = TargetPath(upstream.Project, upstream.Dir, upstream.Paths, item, file);
        if (!upstream.Project.Exists(relative))
        {
            return new FileCheck(relative, null);
        }
        var content = Render(file, upstream.Namespace, upstream.Style, upstream.MenuColor, upstream.IconLibrary, upstream.Rtl, upstream.HeadingFont, out _);
        content = InNamespace(content, upstream.Project, upstream.Dir, upstream.Paths, item, file);
        return new FileCheck(relative, LineDiff.Compare(upstream.Project.ReadText(relative), content,
            $"{relative} (yours)", $"{relative} (blazix {upstream.Version})"));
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

    private static void WriteConfig(string path, JsonObject config) =>
        File.WriteAllText(path, ConfigText(config));

    private static string ConfigText(JsonObject config) => config.ToJsonString(ConfigJson) + "\n";
}
