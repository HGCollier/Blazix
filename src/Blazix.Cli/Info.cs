using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Blazix.Registry;

namespace Blazix.Cli;

/// <summary>
/// shadcn's info and docs: the project as the CLI sees it, and where a component's docs are. An agent skill injects
/// <c>info --json</c> as its project context, so it writes against the namespace, icons and render modes the app has.
/// </summary>
internal static partial class Commands
{
    private const string DocsSite = "https://blazix-ui.com";

    // An agent reads the output as text: apostrophes and angle brackets stay as they are, not \u0027 and \u003C.
    internal static readonly JsonSerializerOptions InfoJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// The docs pages that aren't a registry item's: the guides, the component pages composed of other items, and the
    /// AI Elements, which are patterns composed of them too.
    /// Every registry item but utils has a page at /docs/components/&lt;name&gt;.
    /// </summary>
    private static readonly (string Name, string Path, string Title)[] GuidePages =
    [
        ("installation", "/docs/installation", "Set up a new or existing Blazor app"),
        ("cli", "/docs/cli", "The CLI's commands and options"),
        ("blazix-json", "/docs/blazix-json", "The project's configuration file"),
        ("class-library", "/docs/class-library", "Sharing components between apps with a Razor class library"),
        ("theming", "/docs/theming", "Theme tokens (CSS variables), radius, adding tokens, contrast"),
        ("dark-mode", "/docs/dark-mode", "The .dark class, without a flash on load, and a toggle"),
        ("icons", "/docs/icons", "Icon libraries, <Icon>, labels, migrate icons"),
        ("rtl", "/docs/rtl", "Right-to-left layouts"),
        ("typeset", "/docs/typeset", "Styling rendered Markdown and rich text"),
        ("forms", "/docs/forms", "Forms with EditForm and Field"),
        ("data-annotations", "/docs/forms/data-annotations", "Forms validated with data annotations"),
        ("fluent-validation", "/docs/forms/fluent-validation", "Forms validated with FluentValidation"),
        ("scripted-chat", "/docs/helpers/scripted-chat", "Blazix.Helpers: script a conversation to build, demo and test a chat without a model"),
        ("scroll-fade", "/docs/utils/scroll-fade", "The scroll-fade utility"),
        ("shimmer", "/docs/utils/shimmer", "The shimmer utility"),
        ("skills", "/docs/skills", "The Blazix skill for AI coding agents"),
        ("mcp", "/docs/mcp", "The MCP server, which lets AI tools find and add components"),
        ("registry", "/docs/registry", "Registries: adding from other people's, and running your own"),
        ("registry/getting-started", "/docs/registry/getting-started", "Building a registry of your own"),
        ("registry/namespaces", "/docs/registry/namespaces", "Names for registries: @acme/button"),
        ("registry/directory", "/docs/registry/directory", "The public list of registries"),
        ("registry/authentication", "/docs/registry/authentication", "Private registries, and the keys to them"),
        ("registry/dynamic-search", "/docs/registry/dynamic-search", "Searching a large registry on its server"),
        ("registry/github", "/docs/registry/github", "A GitHub repository as a registry"),
        ("registry/examples", "/docs/registry/examples", "Registry items to start from"),
        ("registry/registry-json", "/docs/registry/registry-json", "registry.json's fields"),
        ("registry/registry-item-json", "/docs/registry/registry-item-json", "A registry item's fields"),
        ("changelog", "/docs/changelog", "What each release changed, and how to upgrade"),
        ("charts", "/charts", "The chart gallery: area, bar, line, pie, radar and radial charts and tooltips, with their code"),
        ("charts/area", "/charts/area", "Area charts, with their code"),
        ("charts/bar", "/charts/bar", "Bar charts, with their code"),
        ("charts/line", "/charts/line", "Line charts, with their code"),
        ("charts/pie", "/charts/pie", "Pie and donut charts, with their code"),
        ("charts/radar", "/charts/radar", "Radar charts, with their code"),
        ("charts/radial", "/charts/radial", "Radial charts, with their code"),
        ("charts/tooltip", "/charts/tooltip", "Chart tooltips, with their code"),
        ("data-table", "/docs/components/data-table", "Tables with sorting, filtering and pagination, built on Table"),
        ("date-picker", "/docs/components/date-picker", "Date pickers built from Popover and Calendar"),
        ("typography", "/docs/components/typography", "Styles for headings, paragraphs, lists and more"),
        ("ai-elements", "/docs/ai-elements", "Patterns for agentic interfaces, built from Blazix components"),
        ("ai-elements/chain-of-thought", "/docs/ai-elements/chain-of-thought", "Displays a summary that expands into the steps an agent took"),
        ("ai-elements/chat", "/docs/ai-elements/chat", "The thread. Message Scroller keeps your place while the reply streams"),
        ("ai-elements/checkpoint", "/docs/ai-elements/checkpoint", "Marks a point in the conversation you can return to"),
        ("ai-elements/confirmation", "/docs/ai-elements/confirmation", "Asks for approval before a tool runs"),
        ("ai-elements/context", "/docs/ai-elements/context", "How much of the context window the conversation has used"),
        ("ai-elements/file-tree", "/docs/ai-elements/file-tree", "The files the agent changed, as a folder tree"),
        ("ai-elements/inline-citation", "/docs/ai-elements/inline-citation", "A source in the sentence that opens on hover"),
        ("ai-elements/message", "/docs/ai-elements/message", "One turn. The person's message, and the agent's reply with its actions"),
        ("ai-elements/model-selector", "/docs/ai-elements/model-selector", "Two menus. One picks the model the agent runs, the other picks how hard it thinks"),
        ("ai-elements/plan", "/docs/ai-elements/plan", "Displays the steps the agent plans to take, and how far it has got"),
        ("ai-elements/prompt-input", "/docs/ai-elements/prompt-input", "A message field with attachments and a send button"),
        ("ai-elements/queue", "/docs/ai-elements/queue", "Displays the agent's todo list, split into what is left and what is done"),
        ("ai-elements/reasoning", "/docs/ai-elements/reasoning", "Displays the agent's thinking as it streams"),
        ("ai-elements/sources", "/docs/ai-elements/sources", "Displays the links the agent used for a reply"),
        ("ai-elements/stack-trace", "/docs/ai-elements/stack-trace", "Displays a failed tool call and its stack frames"),
        ("ai-elements/subagent", "/docs/ai-elements/subagent", "Displays a subagent run, with its tool calls and result"),
        ("ai-elements/suggestion", "/docs/ai-elements/suggestion", "A short prompt you can send to the agent in one click"),
        ("ai-elements/task", "/docs/ai-elements/task", "Displays the steps the agent takes, as it takes them"),
        ("ai-elements/terminal", "/docs/ai-elements/terminal", "Displays a command the agent runs, with its output as it streams"),
        ("ai-elements/test-results", "/docs/ai-elements/test-results", "Displays a test run by the agent, with its suites and failures"),
        ("ai-elements/tool", "/docs/ai-elements/tool", "Displays a tool call the agent makes, from input to output"),
    ];

    public static int Info(Options options, string version)
    {
        // Finding the project can say which one it picked: with --json, stdout is the JSON alone.
        var stdout = Console.Out;
        JsonObject info;
        try
        {
            if (options.Json)
            {
                Console.SetOut(TextWriter.Null);
            }
            info = ProjectInfo(options, version);
        }
        catch (CliException ex) when (options.Json)
        {
            // An agent injects this output, so even a folder with no project gives JSON that says what's wrong.
            info = new JsonObject { ["cliVersion"] = version, ["initialized"] = false, ["error"] = ex.Message };
        }
        finally
        {
            Console.SetOut(stdout);
        }

        if (options.Json)
        {
            Console.WriteLine(info.ToJsonString(InfoJson));
        }
        else
        {
            PrintInfo(info);
        }
        return 0;
    }

    internal static JsonObject ProjectInfo(Options options, string version)
    {
        var workspace = Workspace.Of(ComponentsProject(options));
        var (components, styles, project, server) = workspace;
        // The server project: the styles project of a Web App, or none for a standalone WebAssembly app.
        var host = server != project ? server : null;
        var config = components.ReadConfig();

        var dir = (string?)config?["componentsDir"] ?? "Components/UI";
        var iconLibrary = Icons.Library((string?)config?["iconLibrary"]);
        var iconSet = RegistryIcons.Sets[iconLibrary];
        var standalone = project.IsWebAssembly && host is null;

        var programs = new[] { project, host }.OfType<Project>().Select(p => p.ProgramFile).OfType<string>().Distinct().ToList();
        var programText = string.Concat(programs.Select(File.ReadAllText));

        var framework = standalone ? "blazor-webassembly" : "blazor-web-app";
        if (workspace.IsLibraryAlone)
        {
            framework = "class-library";
        }

        return new JsonObject
        {
            ["cliVersion"] = version,
            ["initialized"] = config is not null,
            ["project"] = new JsonObject
            {
                ["name"] = project.Name,
                ["path"] = project.FilePath,
                ["rootNamespace"] = project.RootNamespace,
            },
            ["host"] = host is null ? null : new JsonObject { ["name"] = host.Name, ["path"] = host.FilePath },
            // The class library with the components and the theme, when apps share one: project is then the app.
            ["library"] = !workspace.IsShared ? null : new JsonObject { ["name"] = components.Name, ["path"] = components.FilePath },
            ["framework"] = framework,
            ["interactivity"] = new JsonObject
            {
                ["server"] = !standalone && programText.Contains("AddInteractiveServerComponents", StringComparison.Ordinal),
                ["webAssembly"] = standalone || programText.Contains("AddInteractiveWebAssemblyComponents", StringComparison.Ordinal),
                ["global"] = standalone ? "InteractiveWebAssembly" : GlobalRenderMode(server),
            },
            ["namespace"] = (string?)config?["namespace"],
            ["componentsDir"] = dir,
            ["version"] = (string?)config?["version"],
            ["rtl"] = (bool?)config?["rtl"] ?? false,
            ["iconLibrary"] = iconLibrary,
            // A blazix.json from before styles is nova: the only style those versions copied.
            ["style"] = Styles.Pick((string?)config?["style"]),
            ["baseColor"] = (string?)config?["baseColor"] ?? ThemeChoices.Default.BaseColor,
            ["menuAccent"] = (string?)config?["menuAccent"] ?? ThemeChoices.Default.MenuAccent,
            ["menuColor"] = Styles.PickMenuColor((string?)config?["menuColor"]),
            // As shadcn's info: the preset for the look the project has now.
            ["preset"] = config is null ? null : ProjectPreset(config, styles).ToJson(),
            ["icons"] = new JsonObject
            {
                ["package"] = Icons.Package(iconLibrary),
                ["namespace"] = iconSet.Namespace,
                ["className"] = iconSet.ClassName,
            },
            // Their URLs alone: a header could hold a key, and an agent reads this.
            ["registries"] = new JsonObject((config?["registries"] as JsonObject ?? []).Select(entry =>
                KeyValuePair.Create(entry.Key, (entry.Value is JsonObject registry ? registry["url"] : entry.Value)?.DeepClone()))),
            ["installed"] = Installed(workspace),
            ["resolvedPaths"] = new JsonObject
            {
                ["blazixJson"] = components.FullPath(ConfigFile),
                ["components"] = components.FullPath(dir),
                ["imports"] = project.ImportsFile,
                ["appCss"] = Path.Combine(server.Directory, "Styles", "app.css"),
                ["themeCss"] = Path.Combine(styles.Directory, "Styles", "theme.css"),
                ["programs"] = new JsonArray([.. programs.Select(p => (JsonNode)p)]),
            },
            ["docs"] = DocsSite + "/docs",
        };
    }

    /// <summary>
    /// The render mode <c>App.razor</c> gives <c>Routes</c>, which makes every page interactive: InteractiveServer, InteractiveAuto...
    /// Null when pages choose their own (the layout then renders statically).
    /// </summary>
    private static string? GlobalRenderMode(Project server)
    {
        foreach (var candidate in new[] { "Components/App.razor", "App.razor" })
        {
            if (server.Exists(candidate) && RoutesRenderMode.Match(server.ReadText(candidate)) is { Success: true } match)
            {
                return match.Groups["mode"].Value.Replace("RenderMode.", "", StringComparison.Ordinal);
            }
        }
        return null;
    }

    private static void PrintInfo(JsonObject info)
    {
        var project = info["project"]!;
        var host = info["host"];
        var interactivity = info["interactivity"]!;
        var installed = ((JsonObject)info["installed"]!).Select(entry => entry.Key).ToList();
        var paths = info["resolvedPaths"]!;
        var modes = new[] { (bool)interactivity["server"]! ? "Server" : null, (bool)interactivity["webAssembly"]! ? "WebAssembly" : null }
            .OfType<string>().ToList();
        var global = (string?)interactivity["global"];

        Console.WriteLine($"Blazix CLI {info["cliVersion"]}\n");
        Console.WriteLine($"  Project       {project["name"]} ({project["path"]})");
        if (host is not null)
        {
            Console.WriteLine($"  Host          {host["name"]}, which serves the CSS and runs Tailwind");
        }
        if (info["library"] is { } library)
        {
            Console.WriteLine($"  Library       {library["name"]}, which has the components and the theme ({library["path"]})");
        }
        var framework = (string)info["framework"]! switch
        {
            "blazor-webassembly" => "Blazor WebAssembly (standalone)",
            "class-library" => "Razor class library, for apps to share",
            _ => "Blazor Web App",
        };
        Console.WriteLine($"  Framework     {framework}");
        Console.WriteLine($"  Render modes  {(modes.Count == 0 ? "none (static server rendering only)" : string.Join(", ", modes))}"
            + (global is null ? "; pages set their own" : $"; {global} everywhere"));
        if (!(bool)info["initialized"]!)
        {
            Console.WriteLine($"\n  No {ConfigFile} yet. Set the project up with: dnx {Dnx.Tool} init");
            return;
        }
        Console.WriteLine($"  Namespace     {info["namespace"]}");
        Console.WriteLine($"  Components    {info["componentsDir"]}: {(installed.Count == 0 ? "none yet" : string.Join(", ", installed))}");
        Console.WriteLine($"  Style         {info["style"]}, {info["menuColor"]} menus");
        Console.WriteLine($"  Icons         {info["iconLibrary"]} ({info["icons"]!["package"]}): <Icon Data=\"{info["icons"]!["className"]}.Name\" />");
        Console.WriteLine($"  RTL           {((bool)info["rtl"]! ? "yes" : "no")}");
        if (info["registries"] is JsonObject { Count: > 0 } registries)
        {
            Console.WriteLine($"  Registries    {string.Join(", ", registries.Select(entry => entry.Key))}");
        }
        Console.WriteLine($"  Theme         {paths["themeCss"]} (base color {info["baseColor"]}, menu accent {info["menuAccent"]})");
        Console.WriteLine($"  Preset        {info["preset"]!["code"]} (dnx {Dnx.Tool} preset resolve lists what it picks)");
        Console.WriteLine($"\n  For an agent, or a script: dnx {Dnx.Tool} info --json");
    }

    public static int Docs(Options options)
    {
        if (options is { Markdown: true, Json: true })
        {
            throw new CliException("--md prints the pages and --json their URLs: pass one");
        }
        // With no names, the guides: what to read beyond a component's own page.
        var wanted = options.Items.Count == 0 ? [.. GuidePages] : FindPages(options.Items);

        if (options.Markdown)
        {
            // With no names, llms.txt: every page, with a line on each.
            return PrintMarkdown(options.Items.Count == 0 ? ["/llms.txt"] : [.. wanted.Select(page => page.Path + ".md")]);
        }

        if (options.Json)
        {
            var array = new JsonArray([.. wanted.Select(JsonNode (page) => new JsonObject
            {
                ["name"] = page.Name, ["url"] = DocsSite + page.Path, ["description"] = page.Title,
            })]);
            Console.WriteLine(array.ToJsonString(InfoJson));
            return 0;
        }

        if (options.Items.Count == 0)
        {
            Console.WriteLine($"Guides (for a component's page: dnx {Dnx.Tool} docs <component>):\n");
        }
        var width = wanted.Max(page => page.Name.Length);
        foreach (var page in wanted)
        {
            Console.WriteLine($"  {page.Name.PadRight(width)}  {DocsSite + page.Path}");
        }
        if (options.Items.Count > 0)
        {
            Console.WriteLine("\nEach component's page has its examples, with their code, and its API reference. To print the pages: --md");
        }
        return 0;
    }

    /// <summary>The docs pages of the components and guides named.</summary>
    private static List<(string Name, string Path, string Title)> FindPages(IEnumerable<string> names)
    {
        var components = Registry.All().Where(item => item.Name != "utils" && !item.IsBlock)
            .Select(item => (item.Name, Path: $"/docs/components/{item.Name}", Title: item.Description))
            .ToList();
        var pages = components.Concat(GuidePages).ToDictionary(page => page.Name, StringComparer.OrdinalIgnoreCase);
        return [.. names.Select(name => pages.TryGetValue(name, out var page)
            ? page
            : throw new CliException($"no docs page '{name}'. Components: {string.Join(", ", components.Select(c => c.Name))}. "
                + $"Guides: {string.Join(", ", GuidePages.Select(g => g.Name))}."))];
    }

    /// <summary>Docs pages as Markdown for the MCP server: the ones named, or a list of the guides.</summary>
    internal static string DocsMarkdown(string[] names) => names.Length == 0
        ? string.Join('\n', GuidePages.Select(page => $"- {page.Name}: {page.Title}"))
        : string.Join("\n\n---\n\n", FindPages(names).Select(page => FetchMarkdown(page.Path + ".md")));

    /// <summary>Prints docs pages as Markdown. See <see cref="FetchMarkdown"/>.</summary>
    private static int PrintMarkdown(List<string> paths)
    {
        var failed = 0;
        for (var i = 0; i < paths.Count; i++)
        {
            try
            {
                var page = FetchMarkdown(paths[i]);
                if (i > 0)
                {
                    Console.WriteLine("\n---\n");
                }
                Console.Write(page);
            }
            catch (CliException ex)
            {
                Console.Error.WriteLine($"error: {ex.Message}");
                failed++;
            }
        }
        return failed == 0 ? 0 : 1;
    }

    /// <summary>
    /// A docs page as Markdown, which the docs site saves beside each page (button.md beside button): every example's
    /// whole source and the API reference, where a page fetched as HTML shows only the first lines of each example. The
    /// site documents the latest version, as the URLs do.
    /// </summary>
    private static string FetchMarkdown(string path)
    {
        var url = DocsSite + path;
        using var http = new HttpClient();
        http.Timeout = TimeSpan.FromSeconds(30);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Blazix.Cli");
        try
        {
            using var response = http.GetAsync(url).GetAwaiter().GetResult();
            return response.IsSuccessStatusCode
                ? response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                : throw new CliException($"{url} answered {(int)response.StatusCode}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new CliException($"couldn't fetch {url}: {ex.Message}");
        }
    }

    [GeneratedRegex("""
        <Routes\b[^>]*@rendermode\s*=\s*"@?\(?\s*(?:new\s+(?:[\w.]+\.)?(?<mode>\w+)RenderMode\s*\(|(?<mode>[\w.]+)\s*\)?")
        """, RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RoutesRenderMode { get; }
}
