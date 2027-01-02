using System.ComponentModel;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Blazix.Cli.Registries;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Blazix.Cli;

/// <summary>
/// The MCP server's tools: shadcn's, with its names, and get_project_info and get_docs, which Blazor needs. Each call reads
/// blazix.json again, so a change to it, or an item added, shows without restarting the server.
/// </summary>
internal sealed partial class McpTools(Options options, string version)
{
    private const string RegistriesHelp = "Registries: @blazix, a name in blazix.json (@acme), a GitHub repository (owner/repo) or a registry.json's URL. Leave out for @blazix and every named one.";
    private const string ItemsHelp = "The items, as the search gives them: button, login-01, @acme/date-field, owner/repo/item or a URL.";
    private const string TypesHelp = "Only items of these types, such as ui, block, component, lib, page, file or theme.";
    private const string LimitHelp = "How many items to return.";
    private const string OffsetHelp = "How many items to skip, for the next page.";

    private const string Checklist = """
        After adding or writing components, check:

        - [ ] `dotnet build` has no errors, and no RZ10012 warnings: one means a component isn't added, or its @using is missing.
        - [ ] Everything `add` printed is done: services registered in every Program.cs it named, and a render mode where it said.
        - [ ] Pages that use the components are interactive: `interactivity` in get_project_info, or `@rendermode` on the page.
        - [ ] Components take `Class`, HTML elements `class`. Parameters are PascalCase, and enums are members (`ButtonVariant.Outline`).
        - [ ] Icons come from the project's library (`icons` in get_project_info), with a label where an icon is all a control has.
        - [ ] Colors are the theme's (`bg-primary`, `text-muted-foreground`), so dark mode works.
        - [ ] No file of the user's was overwritten without their approval.
        - [ ] The page looks right and works with a keyboard, in a browser if you can open one.
        """;

    [McpServerTool(Name = "get_project_info", Title = "Get project info", ReadOnly = true, OpenWorld = false)]
    [Description("The Blazor project as Blazix sees it, as JSON: the components' namespace and folder, the icon library, the render modes, the items already added, the named registries, and the paths of the files to edit. Call it before writing Razor.")]
    public string GetProjectInfo() => Answer(() => Commands.ProjectInfo(options, version).ToJsonString(Commands.RegistryJson));

    [McpServerTool(Name = "get_project_registries", Title = "Get project registries", ReadOnly = true, OpenWorld = false)]
    [Description("The registries the project can add from by name: @blazix, which is Blazix's own, and the ones blazix.json names.")]
    public string GetProjectRegistries() => Answer(() =>
    {
        var names = Commands.NamedRegistries(options);
        var lines = names.All.Select(registry => $"- {registry.Name}: {registry.Url}").Prepend($"- {NamedRegistry.BuiltIn}: Blazix's own components and blocks");
        return $"{string.Join('\n', lines)}\n\nTo name another in blazix.json: dnx -y {Dnx.Tool} -- registry add \"@acme=https://acme.com/r/{{name}}.json\"";
    });

    [McpServerTool(Name = "list_items_in_registries", Title = "List items", ReadOnly = true)]
    [Description("Every item of registries, with its type, its description and what to add it by. To find something, use search_items_in_registries.")]
    public string ListItems(
        [Description(RegistriesHelp)] string[]? registries = null,
        [Description(TypesHelp)] string[]? types = null,
        [Description(LimitHelp)] int limit = 100,
        [Description(OffsetHelp)] int offset = 0) =>
        Answer(() => Find(null, registries, types, limit, offset));

    [McpServerTool(Name = "search_items_in_registries", Title = "Search items", ReadOnly = true)]
    [Description("Finds items by words in their name, title or description. Every word has to match, so use one or two: 'login', 'date', 'sidebar'. Blocks are whole pages.")]
    public string SearchItems(
        [Description("The words to find.")] string query,
        [Description(RegistriesHelp)] string[]? registries = null,
        [Description(TypesHelp)] string[]? types = null,
        [Description(LimitHelp)] int limit = 50,
        [Description(OffsetHelp)] int offset = 0) =>
        Answer(() => Find(query, registries, types, limit, offset));

    [McpServerTool(Name = "view_items_in_registries", Title = "View items", ReadOnly = true)]
    [Description("Items as JSON, with the code of their files and what they depend on, to read before adding them. Blazix's own come in the project's namespace, style and icons. For how to use a component, get_docs is better.")]
    public string ViewItems(
        [Description(ItemsHelp)] string[] items) =>
        Answer(() => items.Length == 0
            ? throw new CliException("say which items to view")
            : Terminal.Json(Commands.ViewItems(options with { Items = [.. items] }, version).ToJsonString(Commands.RegistryJson)));

    [McpServerTool(Name = "get_docs", Title = "Get docs", ReadOnly = true)]
    [Description("The docs pages of Blazix components and guides, as Markdown: every example with its whole Razor source, and the API reference. Read a component's page before using it: its API is Razor, not shadcn's React. Pages are long, so ask for one or two at a time. With no names, lists the guides. Not for blocks or other registries' items: view_items_in_registries shows their code.")]
    public string GetDocs(
        [Description("Components (button, dialog) or guides (forms, theming, charts/area, ai-elements/chat).")] string[]? names = null) =>
        Answer(() => Commands.DocsMarkdown(names ?? []));

    [McpServerTool(Name = "get_add_command_for_items", Title = "Get add command", ReadOnly = true, OpenWorld = false)]
    [Description("The command that adds items to the project, with everything they depend on, for you to run in the terminal. It writes files and adds NuGet packages. An item of another registry is someone else's code: add only from registries the user has named.")]
    public string GetAddCommand(
        [Description(ItemsHelp)] string[] items) =>
        Answer(() => AddCommand(items));

    [McpServerTool(Name = "get_audit_checklist", Title = "Get audit checklist", ReadOnly = true, OpenWorld = false)]
    [Description("What to check after adding components or writing Razor that uses them. Call it once the work is done, before saying so.")]
    public string GetAuditChecklist() => Answer(() => Checklist);

    private string Find(string? query, string[]? registries, string[]? types, int limit, int offset)
    {
        var names = Commands.NamedRegistries(options).WithListed(registries ?? []);
        var asked = registries is { Length: > 0 } ? registries.Distinct().ToList() : RegistrySearch.Registries(names);
        // One that can't be read doesn't hide the others, unless it was asked for.
        var results = RegistrySearch.Search(asked, new SearchQuery(query, types, limit, offset), names, skipFailures: registries is not { Length: > 0 });

        var text = new StringBuilder();
        var matching = query is null ? "" : $" matching \"{query}\"";
        if (results.Items.Count == 0)
        {
            text.Append($"No items{matching} in {string.Join(", ", asked)}{(offset > 0 ? $" after the first {offset}" : "")}.");
        }
        else
        {
            text.Append($"Items {results.Offset + 1}-{results.Offset + results.Items.Count} of {results.Total}{matching}. The name first is what view and add take.\n");
        }
        foreach (var item in results.Items)
        {
            text.Append($"\n- {item.Address} ({RegistrySearch.ShortType(item.Type ?? "item")}, {item.Registry}): {OneLine(item.Description ?? item.Title ?? "")}");
        }
        if (results.HasMore)
        {
            text.Append($"\n\nFor more, use offset {results.Offset + results.Items.Count}.");
        }
        foreach (var (registry, message) in results.Skipped)
        {
            text.Append($"\n\nSkipped {registry}: {message}");
        }
        return Terminal.Clean(text.ToString());
    }

    // So a description can't pass for another item.
    private static string OneLine(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private string AddCommand(string[] items)
    {
        if (items.Length == 0)
        {
            throw new CliException("say which items to add");
        }
        var addresses = items.Select(ItemAddress.Parse).ToList();
        var known = Registry.All().Select(item => item.Name).ToHashSet();
        if (addresses.OfType<ItemAddress.BuiltIn>().FirstOrDefault(item => !known.Contains(item.Name)) is { } unknown)
        {
            throw new CliException($"Blazix has no item '{Terminal.Clean(unknown.Name)}'. Find its name with search_items_in_registries");
        }

        var project = options.Project is null ? "" : $" --project {Argument(options.Project)}";
        // Without the --, dnx reads an argument that starts with @ as the name of a file with more arguments in it.
        var separator = items.Append(options.Project).Any(text => text?.StartsWith('@') is true) ? "-- " : "";
        var command = $"dnx -y {Dnx.Tool} {separator}add {string.Join(' ', items.Select(Argument))}{project}";
        var info = Commands.ProjectInfo(options, version);
        if (!(bool)info["initialized"]!)
        {
            return $"The project isn't set up yet. First run, from the app's folder:\n\ndnx -y {Dnx.Tool} {separator}init{project}\n\nThen:\n\n{command}";
        }
        var installed = (JsonObject)info["installed"]!;
        var added = addresses.Select(address => address.ToString()).Where(installed.ContainsKey).ToList();
        return added.Count == 0
            ? command
            : $"{command}\n\nAlready added: {string.Join(", ", added)}. add keeps the files that are there. --overwrite replaces them, "
                + "with any changes the user made, so ask first.";
    }

    /// <summary>An item for a command line: quoted where a shell would read it as something else, as PowerShell does @acme.</summary>
    private static string Argument(string text)
    {
        if (Plain.IsMatch(text))
        {
            return text;
        }
        return Unsafe.IsMatch(text)
            ? throw new CliException($"'{Terminal.Clean(text)}' has characters that a command line can't take")
            : $"\"{text}\"";
    }

    /// <summary>A tool's answer, or what went wrong, which the AI tool gets as the call's error.</summary>
    private static string Answer(Func<string> answer)
    {
        try
        {
            return answer();
        }
        catch (CliException ex)
        {
            throw new McpException(ex.Message);
        }
    }

    [GeneratedRegex(@"^[\w./:~-][\w./:~#=-]*\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Plain { get; }

    [GeneratedRegex(@"[""`$\\%!\p{C}]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Unsafe { get; }
}
