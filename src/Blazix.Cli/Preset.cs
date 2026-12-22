using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Blazix.Cli;

/// <summary>shadcn's preset command: what a preset code picks, and the code for the look a project has.</summary>
internal static partial class Commands
{
    // The order shadcn's preset command lists a code's choices in.
    private static readonly string[] PresetKeys =
        ["style", "baseColor", "theme", "chartColor", "iconLibrary", "font", "fontHeading", "radius", "menuAccent", "menuColor"];

    /// <summary>A preset's code and choices, and the choices that are a default because nothing says what they are.</summary>
    private sealed record PresetInfo(string Code, IReadOnlyDictionary<string, string> Choices, IReadOnlyList<string> Fallbacks)
    {
        public JsonObject Values => [.. PresetKeys.Select(key => KeyValuePair.Create(key, (JsonNode?)Choices[key]))];

        public JsonArray FallbackNames => [.. Fallbacks.Select(key => (JsonNode)key)];

        public JsonObject ToJson() => new() { ["code"] = Code, ["fallbacks"] = FallbackNames, ["values"] = Values };
    }

    public static int PresetDecode(Options options)
    {
        var preset = DecodedPreset(options, "decode");
        if (options.Json)
        {
            Console.WriteLine(new JsonObject
            {
                ["code"] = preset.Code,
                ["version"] = preset.Code[..1],
                ["values"] = preset.Values,
                ["derived"] = preset.FallbackNames,
                ["url"] = PresetUrl(preset.Code),
            }.ToJsonString(InfoJson));
            return 0;
        }
        PrintPreset(preset, "Not in the code: older codes have no chart color, so this is the one their theme came with.");
        return 0;
    }

    public static int PresetUrl(Options options)
    {
        Console.WriteLine(PresetUrl(DecodedPreset(options, "url").Code));
        return 0;
    }

    public static int PresetOpen(Options options)
    {
        var url = PresetUrl(DecodedPreset(options, "open").Code);
        Console.WriteLine($"Opening {url} in your browser.");
        try
        {
            // The shell's handler for a URL: the default browser (open on macOS, xdg-open on Linux).
            using var browser = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or PlatformNotSupportedException)
        {
            throw new CliException($"couldn't open a browser: {ex.Message}");
        }
        return 0;
    }

    public static int PresetResolve(Options options)
    {
        if (options.Items.Count > 0)
        {
            throw new CliException("preset resolve reads the project's preset, so it takes no code. For what a code picks: preset decode <code>");
        }
        // Finding the project can say which one it picked: with --json, stdout is the JSON alone.
        var stdout = Console.Out;
        PresetInfo? preset;
        try
        {
            if (options.Json)
            {
                Console.SetOut(TextWriter.Null);
            }
            var project = ComponentsProject(options);
            var configPath = Path.Combine(project.Directory, ConfigFile);
            var config = File.Exists(configPath) ? JsonNode.Parse(File.ReadAllText(configPath)) as JsonObject : null;
            preset = config is null ? null : ProjectPreset(config, Layout(project).Styles);
        }
        finally
        {
            Console.SetOut(stdout);
        }

        if (options.Json)
        {
            Console.WriteLine(preset?.ToJson().ToJsonString(InfoJson) ?? "null");
        }
        else if (preset is null)
        {
            Console.WriteLine($"No {ConfigFile} found. Set the project up with: dnx Blazix.Cli init");
        }
        else
        {
            PrintPreset(preset, "The project's own value isn't one of the create page's options, so this is the style's default.");
        }
        return 0;
    }

    /// <summary>
    /// The preset for a project's look, as shadcn's resolveProjectPreset finds it: the style, icons and menus blazix.json
    /// sets, and the colors, radius and fonts theme.css has now, edits included. A value that's none of the create page's
    /// takes the default of the style's named preset.
    /// </summary>
    private static PresetInfo ProjectPreset(JsonObject config, Project styles)
    {
        var style = Styles.Pick((string?)config["style"]);
        var baseColor = (string?)config["baseColor"] ?? ThemeChoices.Default.BaseColor;
        var menuAccent = (string?)config["menuAccent"] ?? ThemeChoices.Default.MenuAccent;
        var css = styles.Exists("Styles/theme.css") ? styles.ReadText("Styles/theme.css") : "";
        var theme = Theme.Detect(css, baseColor);
        var found = new Dictionary<string, string?>
        {
            ["style"] = style,
            ["baseColor"] = Theme.BaseColorNames.Contains(baseColor) ? baseColor : null,
            ["theme"] = theme.Theme,
            ["chartColor"] = theme.ChartColor,
            ["iconLibrary"] = Icons.Library((string?)config["iconLibrary"]),
            ["font"] = theme.Font,
            ["fontHeading"] = theme.FontHeading,
            ["radius"] = theme.Radius,
            ["menuAccent"] = menuAccent is "subtle" or "bold" ? menuAccent : null,
            ["menuColor"] = Styles.PickMenuColor((string?)config["menuColor"]),
        };
        var defaults = PresetCode.Decode(PresetCode.Named[style])!;
        var choices = PresetKeys.ToDictionary(key => key, key => found[key] ?? defaults[key]);
        return new PresetInfo(PresetCode.Encode(key => choices[key]), choices, [.. PresetKeys.Where(key => found[key] is null)]);
    }

    /// <summary>The preset a command was given: a code, or what init --preset takes for one (a style's name, the create page's URL).</summary>
    private static PresetInfo DecodedPreset(Options options, string command)
    {
        if (options.Items is not [var preset])
        {
            throw new CliException($"preset {command} takes one preset code: blazix preset {command} b2fA");
        }
        var code = PresetCode.Resolve(preset) ?? throw NotAPreset(preset);
        // A version "a" code has no chart color of its own.
        return new PresetInfo(code, PresetCode.Decode(code)!, code[0] == 'a' ? ["chartColor"] : []);
    }

    private static string PresetUrl(string code) => $"{CreateUrl}?preset={code}";

    private static void PrintPreset(PresetInfo preset, string fallbackNote)
    {
        Console.WriteLine("Preset");
        List<(string Key, string Value)> rows =
        [
            ("code", preset.Code),
            ("version", preset.Code[..1]),
            .. PresetKeys.Select(key => (key, preset.Choices[key] + (preset.Fallbacks.Contains(key) ? "*" : ""))),
            ("url", PresetUrl(preset.Code)),
        ];
        foreach (var (key, value) in rows)
        {
            Console.WriteLine($"  {key,-12} {value}");
        }
        if (preset.Fallbacks.Count > 0)
        {
            Console.WriteLine($"\n  * {fallbackNote}");
        }
    }
}
