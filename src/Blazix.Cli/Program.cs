using System.Reflection;
using Blazix.Cli;

// blazix: copies styled components into a Blazor project.
//   init --name <name>   create a Blazor app and set it up (create does the same)
//   init                 set up Tailwind (no Node), theme tokens, Blazix.Primitives, the icon package and usings
//   init <item...>       the same, with a design system's settings, components and theme
//   apply <preset>       restyle the project with a preset from https://blazix-ui.com/create
//   preset <command>     what a preset code picks, the project's own code, and the create page's URL for one
//   add <item...>|--all  copy components (and their dependencies) into your project, with their icon package: Blazix's
//                        by name, others' by URL, file or owner/repo/item
//   diff [item...]       preview what add --overwrite would change in your components
//   list                 show what's available
//   search [registry...] find items in registries: Blazix's and the ones blazix.json names, or the ones given
//   view <item...>       an item's JSON, with its files, to read before adding it
//   fonts [font...]      self-host fonts for your own styles (a typeset), or list them
//   info [--json]        the project as the CLI sees it: config, installed components, icons, paths
//   docs [item...]       the docs pages of components and guides
//   mcp                  the MCP server, which an AI tool starts to find and add components
//   mcp init             set up an AI tool to start it
//   build [registry]     turn a registry.json into the JSON files add reads, for any static host
//   registry add         name a registry in blazix.json, for addresses like @acme/button
//   registry validate    check a registry.json, or a GitHub repository's
//   migrate rtl [path]   make components you already copied right-to-left ready
//   migrate icons [path] move the icons of components you already copied to another library's, asking and confirming first
//   migrate base-color   change the grays in Styles/theme.css to another base color's
//   migrate --list       the migrations

var version = typeof(Registry).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
    .InformationalVersion.Split('+')[0];

try
{
    return args switch
    {
        ["init" or "create", .. var rest] => Commands.Init(Options.Parse(rest), version),
        ["apply", .. var rest] => Commands.Apply(Options.Parse(rest), version),
        ["preset", "decode", .. var rest] => Commands.PresetDecode(Options.Parse(rest)),
        ["preset", "resolve" or "info", .. var rest] => Commands.PresetResolve(Options.Parse(rest)),
        ["preset", "url", .. var rest] => Commands.PresetUrl(Options.Parse(rest)),
        ["preset", "open", .. var rest] => Commands.PresetOpen(Options.Parse(rest)),
        ["add", .. var rest] => Commands.Add(Options.Parse(rest), version),
        ["diff", .. var rest] => Commands.Diff(Options.Parse(rest), version),
        ["list", .. var rest] => Commands.List(Options.Parse(rest)),
        ["search", .. var rest] => Commands.Search(Options.Parse(rest)),
        ["view", .. var rest] => Commands.View(Options.Parse(rest), version),
        ["fonts", .. var rest] => Commands.InstallFonts(Options.Parse(rest)),
        ["info", .. var rest] => Commands.Info(Options.Parse(rest), version),
        ["docs", .. var rest] => Commands.Docs(Options.Parse(rest)),
        ["build", .. var rest] => Commands.Build(Options.Parse(rest)),
        ["mcp", "init", .. var rest] => Commands.McpInit(Options.Parse(rest)),
        ["mcp", .. var rest] => Commands.Mcp(Options.Parse(rest), version),
        ["registry", "build", .. var rest] => Commands.Build(Options.Parse(rest)),
        ["registry", "add", .. var rest] => Commands.AddRegistries(Options.Parse(rest)),
        ["registry", "validate", .. var rest] => Commands.ValidateRegistry(Options.Parse(rest)),
        ["migrate"] => Commands.ListMigrations(),
        ["migrate", .. var rest] when rest.Contains("--list") || rest.Contains("-l") => Commands.ListMigrations(),
        ["migrate", "rtl", .. var rest] => Commands.MigrateRtl(Options.Parse(rest)),
        ["migrate", "icons", .. var rest] => Commands.MigrateIcons(Options.Parse(rest), version),
        ["migrate", "base-color", .. var rest] => Commands.MigrateBaseColor(Options.Parse(rest)),
        ["migrate", var name, ..] => Commands.UnknownMigration(name),
        // Not for apps: the docs build renders its RTL examples and its installation steps from copies made by these.
        ["rtl-copy", var from, var to, var ns] => Commands.RegistryCopy(from, to, ns, rtl: true),
        ["copy", var from, var to, var ns] => Commands.RegistryCopy(from, to, ns, rtl: false),
        ["copy", var from, var to, var ns, var style] => Commands.RegistryCopy(from, to, ns, rtl: false, Styles.Pick(style)),
        ["style-css", var to] => Commands.StyleCss(to),
        ["--version"] => Print(version),
        _ => Print(Commands.Usage),
    };
}
catch (CliException ex)
{
    await Console.Error.WriteLineAsync($"error: {ex.Message}");
    return 1;
}

static int Print(string text)
{
    Console.WriteLine(text);
    return 0;
}
