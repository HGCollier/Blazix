using System.Text.Json.Nodes;

namespace Blazix.Cli;

internal static partial class Commands
{
    private const string CreateUrl = DocsSite + "/create";

    // What apply --only takes, as shadcn's: the theme's colors, radius and menu accent, or its fonts.
    private static readonly string[] ApplyParts = ["theme", "font"];

    /// <summary>
    /// shadcn's apply: gives a project a preset's look. It rewrites Styles/theme.css and blazix.json, and adds the
    /// components you've added again, overwriting them, in the preset's style, icons and menus. --only theme or --only font
    /// rewrites theme.css's colors, radius and menu accent, or its fonts, and leaves the rest, the components too.
    /// </summary>
    public static int Apply(Options options, string version)
    {
        if (options.IsPreview)
        {
            throw new CliException("--dry-run, --diff and --view are add's: apply has no preview");
        }
        if (options.IconLibrary is not null)
        {
            throw new CliException("apply takes the preset's icons, so it has no --icon-library. To change them alone: migrate icons --to <name>");
        }
        var preset = PresetArgument(options);
        if (preset is null)
        {
            Console.WriteLine($"Pick a preset at {CreateUrl}, then run: dnx {Dnx.Tool} apply --preset <code>");
            return 0;
        }
        var code = PresetCode.Resolve(preset) ?? throw NotAPreset(preset);
        var only = ApplyOnly(options.Only);

        var workspace = Workspace.Of(ComponentsProject(options));
        var (project, styles, _, _) = workspace;
        var config = project.ReadConfig()
            ?? throw new CliException($"no {ConfigFile} found: apply changes a project init set up. Run 'dnx {Dnx.Tool} init --preset {code}' first.");
        var presetOptions = WithPreset(new Options([], null, null, false, false, false, false, Preset: code));
        var style = Styles.Pick(presetOptions.Style);
        var menuColor = Styles.PickMenuColor(presetOptions.MenuColor);
        // The style and menus the theme is for: the preset's, or with --only, which leaves the components, the project's.
        var themeStyle = only is null ? style : Styles.Pick((string?)config["style"]);
        var themeMenuColor = only is null ? menuColor : Styles.PickMenuColor((string?)config["menuColor"]);

        // The choices theme.css keeps: the preset's, or with --only, the preset's part and the current theme's others.
        var currentCss = styles.Exists(ThemeFile) ? styles.ReadText(ThemeFile) : "";
        var current = Theme.ReadChoices(currentCss);
        var hasPointer = Theme.HasPointer(currentCss);
        if (only is not null && current is null)
        {
            throw new CliException("apply --only keeps the rest of Styles/theme.css, and its header doesn't say what that is "
                + "(it was written before 0.11.0, edited, or has a font from another registry). Run apply without --only, which rewrites all of it.");
        }
        var picked = Theme.Resolve(presetOptions with { Pointer = current?.Pointer ?? hasPointer }, themeStyle, themeMenuColor);
        var theme = only switch
        {
            null => picked,
            _ when only.Contains("theme") && only.Contains("font") => picked,
            _ when only.Contains("theme") => picked with { Font = current!.Font, FontHeading = current.FontHeading },
            _ => current! with { Font = picked.Font, FontHeading = picked.FontHeading },
        };
        var reinstall = only is null ? AddedComponents(config) : [];

        if (!options.Yes)
        {
            Console.WriteLine(only is null
                ? $"apply overwrites Styles/theme.css, and the components you've added, in {style} with {presetOptions.IconLibrary} icons."
                : $"apply overwrites Styles/theme.css's {string.Join(" and ", only.Select(part => part == "font" ? "fonts" : "colors, radius and menu accent"))}.");
            if (reinstall.Count > 0)
            {
                Console.WriteLine($"  It adds again: {string.Join(", ", reinstall)}");
            }
            if (project.IsSharedLibrary)
            {
                Console.WriteLine($"  They're in {project.Name}, so every app that uses it changes.");
            }
            Console.WriteLine("  Commit or stash your changes first, so you can go back.");
            if (!Confirm("Apply the preset?"))
            {
                return 1;
            }
        }

        // The fonts first: a failed download leaves the project as it was. --only theme keeps the fonts, and their files.
        WriteTheme(styles, theme, themeStyle, only is null || only.Contains("font") ? DownloadFonts(theme, styles.AssetPath) : []);
        if (only is null || only.Contains("theme"))
        {
            config["baseColor"] = theme.BaseColor;
            config["menuAccent"] = theme.MenuAccent;
        }
        var previousLibrary = Icons.Library((string?)config["iconLibrary"]);
        if (only is null)
        {
            config["style"] = style;
            config["iconLibrary"] = Icons.Library(presetOptions.IconLibrary);
            config["menuColor"] = menuColor;
        }
        WriteConfig(project, config);
        Console.WriteLine($"  wrote {project.OutputPrefix}{ConfigFile}");

        if (only is null)
        {
            var iconLibrary = (string)config["iconLibrary"]!;
            if (!options.SkipPackage)
            {
                project.EnsurePackage(Icons.Package(iconLibrary), version);
            }
            if (reinstall.Count > 0)
            {
                Add(options with { Items = reinstall, All = false, Overwrite = true, Preset = null }, version);
            }
            if (previousLibrary != iconLibrary)
            {
                Console.WriteLine($"{project.Name} still references {Icons.Package(previousLibrary)}: remove it once nothing of yours draws its icons"
                    + (project.IsSharedLibrary ? ", in any app that uses it: their blocks keep the icons they came with." : "."));
            }
        }
        // The fonts the theme had and no longer has. They stay: the app's own styles may use them (blazix fonts installs there too).
        var dropped = current is null ? [] : new[] { current.Font, current.FontHeading }
            .Except([theme.Font, theme.FontHeading, "inherit"]).Distinct().ToList();
        foreach (var font in dropped)
        {
            Console.WriteLine($"{styles.OutputPrefix}Styles/Fonts/{font}.css and wwwroot/fonts/{font} aren't the theme's now: delete them unless your own styles use {Fonts.Get(font).Title}.");
        }
        Console.WriteLine($"\nApplied preset {code}.");
        return 0;
    }

    /// <summary>The preset apply was given, as its argument or with --preset (the same either way, if both).</summary>
    private static string? PresetArgument(Options options)
    {
        if (options.Items.Count > 1)
        {
            throw new CliException("apply takes one preset");
        }
        var positional = options.Items.Count == 1 ? options.Items[0] : null;
        if (positional is not null && options.Preset is not null && positional != options.Preset)
        {
            throw new CliException("two different presets: give it as the argument or with --preset, not both");
        }
        return options.Preset ?? positional;
    }

    /// <summary>The parts --only names, or null for all of them.</summary>
    private static HashSet<string>? ApplyOnly(string? only)
    {
        if (only is null)
        {
            return null;
        }
        var parts = only.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.ToLowerInvariant() is "fonts" ? "font" : part.ToLowerInvariant())
            .ToHashSet();
        return parts.Count > 0 && parts.All(ApplyParts.Contains)
            ? parts
            : throw new CliException($"--only takes {string.Join(", ", ApplyParts)}, or both: --only theme,font");
    }

    /// <summary>The components blazix.json says were added: not the blocks, which are pages you've made your own.</summary>
    private static List<string> AddedComponents(JsonObject config)
    {
        var installed = config["installed"] as JsonObject ?? [];
        var items = Registry.All().Where(item => !item.IsBlock).Select(item => item.Name).ToHashSet();
        return [.. installed.Select(kv => kv.Key).Where(items.Contains).Order()];
    }

    /// <summary>
    /// The options with the preset's choices for the ones not given: a flag given as well wins. A choice Blazix doesn't have
    /// (the gray base color), or a theme the base color doesn't take, gives way to the default, as on the create page.
    /// </summary>
    private static Options WithPreset(Options options)
    {
        if (options.Preset is null)
        {
            return options;
        }
        var code = PresetCode.Resolve(options.Preset) ?? throw NotAPreset(options.Preset);
        var choices = PresetCode.Decode(code)!;
        var baseColor = options.BaseColor is { } given ? Theme.PickBaseColor(given) : choices["baseColor"];
        if (!Theme.BaseColorNames.Contains(baseColor))
        {
            Console.WriteLine($"  The preset's base color, {baseColor}, isn't one of Blazix's: {ThemeChoices.Default.BaseColor} instead.");
            baseColor = ThemeChoices.Default.BaseColor;
        }
        var themes = Theme.ThemesFor(baseColor);
        return options with
        {
            Style = options.Style ?? choices["style"],
            IconLibrary = options.IconLibrary ?? choices["iconLibrary"],
            MenuColor = options.MenuColor ?? choices["menuColor"],
            BaseColor = baseColor,
            Theme = options.Theme ?? (themes.Contains(choices["theme"]) ? choices["theme"] : baseColor),
            ChartColor = options.ChartColor ?? (themes.Contains(choices["chartColor"]) ? choices["chartColor"] : baseColor),
            Radius = options.Radius ?? choices["radius"],
            Font = options.Font ?? choices["font"],
            FontHeading = options.FontHeading ?? choices["fontHeading"],
            MenuAccent = options.MenuAccent ?? choices["menuAccent"],
        };
    }

    private static CliException NotAPreset(string preset) =>
        new($"'{preset}' isn't a preset. Give a code from {CreateUrl}, the create page's URL, or a style's name: "
            + string.Join(", ", PresetCode.Named.Keys));

    /// <summary>The theme's fonts, downloaded.</summary>
    private static List<(Font Font, Fonts.Files Files)> DownloadFonts(ThemeChoices theme, string assetPath) =>
        DownloadFonts(theme.FontHeading == "inherit" ? [theme.Font] : new[] { theme.Font, theme.FontHeading }, "Styles/theme.css imports it", assetPath);

    private static List<(Font Font, Fonts.Files Files)> DownloadFonts(IEnumerable<string> names, string importedBy, string assetPath)
    {
        using var http = new HttpClient();
        var fonts = new List<(Font Font, Fonts.Files Files)>();
        foreach (var name in names)
        {
            var font = Fonts.Get(name);
            Console.WriteLine($"  downloading {font.Title} ({font.Package} {font.Version})");
            fonts.Add((font, Fonts.Download(font, http, importedBy, assetPath)));
        }
        return fonts;
    }

    /// <summary>Styles/theme.css for the theme, and its fonts' files.</summary>
    private static void WriteTheme(Project styles, ThemeChoices theme, string style, List<(Font Font, Fonts.Files Files)> fonts)
    {
        foreach (var (font, files) in fonts)
        {
            WriteFontFiles(styles, font, files);
        }
        styles.WriteFile(ThemeFile, Theme.Css(theme, style));
    }

    private static void WriteFontFiles(Project styles, Font font, Fonts.Files files)
    {
        foreach (var (path, bytes) in files.Assets)
        {
            styles.WriteBytes(path, bytes);
        }
        if (styles.Preview is null)
        {
            Console.WriteLine($"  wrote {styles.OutputPrefix}wwwroot/fonts/{font.Name} ({files.Assets.Count} files)");
        }
        styles.WriteFile($"Styles/Fonts/{font.Name}.css", files.Css);
    }
}
