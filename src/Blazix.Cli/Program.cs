using Blazix.Cli;

var version = Dnx.Version;

try
{
    return args switch
    {
        _ when args.Contains("--help") || args.Contains("-h") => Print(Commands.Usage),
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
