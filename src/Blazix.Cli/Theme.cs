using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blazix.Cli;

/// <summary>
/// The look init gives Styles/theme.css, as shadcn's create picks it: a base color (the grays), a theme (the primary
/// color, or the base color's own), the chart colors, the radius, the fonts, the menu accent and the pointer cursor.
/// </summary>
internal sealed record ThemeChoices(
    string BaseColor, string Theme, string ChartColor, string Radius, string Font, string FontHeading, string MenuAccent, bool Pointer)
{
    public static readonly ThemeChoices Default = new("neutral", "neutral", "neutral", "default", "geist", "inherit", "subtle", false);
}

internal static partial class Theme
{
    private static readonly Lazy<JsonObject> Catalog = new(() => JsonNode.Parse(Registry.Read("Setup/themes.json"))!.AsObject());

    private static JsonObject BaseColors => Catalog.Value["baseColors"]!.AsObject();
    private static JsonObject Themes => Catalog.Value["themes"]!.AsObject();
    private static JsonObject Radii => Catalog.Value["radii"]!.AsObject();

    // The radius the base colors set, which the default choice keeps.
    private const string DefaultRadius = "0.625rem";

    private static readonly string[] MenuAccents = ["subtle", "bold"];

    /// <summary>Whether any of init's theme options was given.</summary>
    public static bool Requested(Options options) =>
        options.BaseColor is not null || options.Theme is not null || options.ChartColor is not null || options.Radius is not null
        || options.Font is not null || options.FontHeading is not null || options.MenuAccent is not null || options.Pointer;

    /// <summary>
    /// The options' choices, checked, with the defaults of those not given (the theme is the base color's own), and kept
    /// as shadcn's create keeps them for <paramref name="style"/> and <paramref name="menuColor"/> (see
    /// <see cref="PresetCode.Normalize"/>).
    /// </summary>
    public static ThemeChoices Resolve(Options options, string style, string menuColor)
    {
        var defaults = ThemeChoices.Default;
        var baseColor = Pick(options.BaseColor ?? defaults.BaseColor, BaseColors.Select(kv => kv.Key), "base color");
        var themes = ThemesFor(baseColor);
        var theme = Pick(options.Theme ?? baseColor, themes, "theme", $" for base color {baseColor}");
        var chartColor = Pick(options.ChartColor ?? theme, themes, "chart color", $" for base color {baseColor}");
        var radius = Pick(options.Radius ?? defaults.Radius, Radii.Select(kv => kv.Key), "radius");
        var font = Pick(options.Font ?? defaults.Font, Fonts.Names, "font");
        var fontHeading = Pick(options.FontHeading ?? defaults.FontHeading, ["inherit", .. Fonts.Names], "heading font");
        var menuAccent = Pick(options.MenuAccent ?? defaults.MenuAccent, MenuAccents, "menu accent");
        var choices = new Dictionary<string, string>
        {
            ["style"] = style, ["radius"] = radius, ["menuColor"] = menuColor, ["menuAccent"] = menuAccent, ["font"] = font, ["fontHeading"] = fontHeading,
        };
        PresetCode.Normalize(choices);
        return new ThemeChoices(baseColor, theme, chartColor, choices["radius"], font, choices["fontHeading"], choices["menuAccent"], options.Pointer);
    }

    /// <summary>The base colors, as themes.json lists them.</summary>
    public static IEnumerable<string> BaseColorNames => BaseColors.Select(kv => kv.Key);

    /// <summary>The themes a base color takes: its own, and the colored ones.</summary>
    public static List<string> ThemesFor(string baseColor) => [baseColor, .. Themes.Select(kv => kv.Key)];

    private static string Pick(string value, IEnumerable<string> allowed, string what, string context = "")
    {
        var key = value.Trim().ToLowerInvariant();
        var names = allowed.ToList();
        return names.Contains(key) ? key : throw new CliException($"unknown {what} '{value}'{context}. Available: {string.Join(", ", names)}");
    }

    /// <summary>
    /// Styles/theme.css for the choices: the registry's (neutral, Geist) with the colors, radius and fonts swapped, and
    /// the fonts' @font-face files imported. As shadcn's create builds it: the base color's tokens, then the theme's over
    /// them, then the chart color's chart-1 to chart-5; a bold menu accent makes accent the primary color.
    /// </summary>
    public static string Css(ThemeChoices choices, string style)
    {
        var light = Vars(BaseColors[choices.BaseColor]!["light"]);
        var dark = Vars(BaseColors[choices.BaseColor]!["dark"]);
        if (choices.Theme != choices.BaseColor)
        {
            Overlay(light, Vars(Themes[choices.Theme]!["light"]));
            Overlay(dark, Vars(Themes[choices.Theme]!["dark"]));
        }
        var chart = choices.ChartColor == choices.BaseColor ? BaseColors[choices.BaseColor]! : Themes[choices.ChartColor]!;
        for (var i = 1; i <= 5; i++)
        {
            light[$"chart-{i}"] = (string)chart["light"]![$"chart-{i}"]!;
            dark[$"chart-{i}"] = (string)chart["dark"]![$"chart-{i}"]!;
        }
        if (choices.MenuAccent == "bold")
        {
            foreach (var vars in new[] { light, dark })
            {
                vars["accent"] = vars["primary"];
                vars["accent-foreground"] = vars["primary-foreground"];
            }
        }
        if ((string?)Radii[choices.Radius] is { } radius)
        {
            light["radius"] = radius;
        }

        // The working copy's line endings are the checkout's; the replacements below are written with \n.
        var css = Registry.Read("Setup/theme.css").ReplaceLineEndings("\n");
        css = SetBlock(css, ":root", light);
        css = SetBlock(css, ".dark", dark);

        var body = Fonts.Get(choices.Font);
        var heading = choices.FontHeading == "inherit" ? $"var({body.Variable})" : Fonts.Get(choices.FontHeading).Family;
        css = Replace(css, DefaultFontLines(),
            $"  {body.Variable}: {body.Family};\n  --font-heading: {heading};\n", "the font tokens");
        css = Replace(css, "    @apply font-sans;\n", $"    @apply {body.Variable[2..]};\n", "the html font");
        if (choices.Pointer)
        {
            css = Replace(css, BodyRuleEnd, BodyRuleEnd + PointerRule, "the body rule");
        }

        var fonts = choices.FontHeading == "inherit" ? [choices.Font] : new[] { choices.Font, choices.FontHeading };
        var imports = string.Concat(fonts.Select(f => $"@import \"./Fonts/{f}.css\";\n"));
        css = Replace(css, HeaderEnd, HeaderEnd + imports + "\n", "the header comment");
        return Replace(css, DefaultSummary, Summary(choices, style), "the header's summary");
    }

    /// <summary>The header comment's first line, which gives the choices (<see cref="ReadChoices"/> reads them back).</summary>
    private static string Summary(ThemeChoices c, string style)
    {
        var parts = new List<string> { $"style \"{style}\"", $"base color \"{c.BaseColor}\"", $"theme \"{c.Theme}\"" };
        if (c.ChartColor != c.Theme)
        {
            parts.Add($"chart color \"{c.ChartColor}\"");
        }
        if (c.Radius != "default")
        {
            parts.Add($"radius \"{c.Radius}\"");
        }
        parts.Add($"font {Fonts.Get(c.Font).Title}");
        if (c.FontHeading != "inherit")
        {
            parts.Add($"heading font {Fonts.Get(c.FontHeading).Title}");
        }
        if (c.MenuAccent != "subtle")
        {
            parts.Add($"menu accent \"{c.MenuAccent}\"");
        }
        if (c.Pointer)
        {
            parts.Add("pointer cursor");
        }
        // Wrapped as the rest of the comment is, under 120 columns.
        var lines = new List<string> { "  Design tokens for Blazix components:" };
        foreach (var part in parts.Select((p, i) => p + (i < parts.Count - 1 ? "," : ".")))
        {
            if (lines[^1].Length + 1 + part.Length > 118)
            {
                lines.Add(" ");
            }
            lines[^1] += " " + part;
        }
        return string.Concat(lines.Select(line => line + "\n"));
    }

    /// <summary>
    /// The choices a theme.css init or apply wrote was made with, from its header comment (see <see cref="Summary"/>): apply
    /// --only keeps the ones it doesn't change. Null when the header doesn't give them, as before 0.11.0.
    /// </summary>
    public static ThemeChoices? ReadChoices(string css)
    {
        var start = css.IndexOf("Design tokens for Blazix components:", StringComparison.Ordinal);
        var end = start < 0 ? -1 : css.IndexOf(".\n", start, StringComparison.Ordinal);
        if (end < 0)
        {
            return null;
        }
        var summary = Whitespace.Replace(css[start..end], " ");
        var baseColor = Quoted("base color");
        var theme = Quoted("(?<!chart color )theme");
        var font = BodyFont.Match(summary) is { Success: true } body ? FontNamed(body.Groups["title"].Value) : null;
        if (baseColor is null || theme is null || font is null)
        {
            return null;
        }
        var heading = HeadingFont.Match(summary) is { Success: true } h ? FontNamed(h.Groups["title"].Value) : "inherit";
        return heading is null
            ? null
            : new ThemeChoices(baseColor, theme, Quoted("chart color") ?? theme, Quoted("radius") ?? "default", font, heading,
                Quoted("menu accent") ?? "subtle", summary.Contains("pointer cursor", StringComparison.Ordinal));

        string? Quoted(string name)
        {
            var pattern = $"""
                \b{name} "(?<value>[^"]+)"
                """;
            return Regex.Match(summary, pattern, RegexOptions.None, TimeSpan.FromSeconds(1)) is { Success: true } m ? m.Groups["value"].Value : null;
        }

        static string? FontNamed(string title) => Fonts.Names.FirstOrDefault(name => Fonts.Get(name).Title == title.Trim());
    }

    /// <summary>What <see cref="Detect"/> found in a theme.css: null for a value that's none of init's.</summary>
    public sealed record Detected(string? Theme, string? ChartColor, string? Radius, string? Font, string? FontHeading);

    /// <summary>
    /// The choices a theme.css has now, from its values rather than its header, so an edited color or font counts. The theme is
    /// the one with its primary color, and the chart color the one with its chart-1, in light and dark mode both.
    /// </summary>
    public static Detected Detect(string css, string baseColor)
    {
        var light = Declarations(css, ":root");
        var dark = Declarations(css, ".dark");
        var tokens = Declarations(css, "@theme");
        var radius = light.GetValueOrDefault("radius");
        var body = Fonts.Names.Select(Fonts.Get).FirstOrDefault(font => tokens.GetValueOrDefault(font.Variable[2..]) == font.Family);
        // Without the token, as before 0.11.0, the components' titles are in the body font.
        var heading = tokens.GetValueOrDefault("font-heading");
        var bodyToken = heading is "var(--font-sans)" or "var(--font-serif)" or "var(--font-mono)" ? heading["var(--".Length..^1] : null;
        var headingFamily = bodyToken is null ? heading : tokens.GetValueOrDefault(bodyToken);
        var headingFont = Fonts.Names.FirstOrDefault(name => Fonts.Get(name).Family == headingFamily);
        var inherits = heading is null || (headingFont is null ? bodyToken is not null : headingFont == body?.Name);
        return new Detected(
            Matching("primary"),
            Matching("chart-1"),
            radius is "0rem" ? "none" : Radii.Select(kv => kv.Key).FirstOrDefault(name => radius == ((string?)Radii[name] ?? DefaultRadius)),
            body?.Name,
            inherits ? "inherit" : headingFont);

        string? Matching(string token) => ThemesFor(baseColor).FirstOrDefault(theme =>
            (theme == baseColor ? BaseColors[theme] : Themes[theme]) is { } colors
            && (string?)colors["light"]?[token] == light.GetValueOrDefault(token)
            && (string?)colors["dark"]?[token] == dark.GetValueOrDefault(token));
    }

    /// <summary>Whether the stylesheet's rule for <paramref name="selector"/> (:root, .dark or @theme) sets the variable, named without its dashes.</summary>
    public static bool Sets(string css, string selector, string name) => Declarations(css, selector).ContainsKey(name);

    /// <summary>
    /// The stylesheet with these values for the variables it sets already, each in its own rule. Variables it doesn't set are
    /// left out: they're new, so they go into Styles/registry.css.
    /// </summary>
    public static string WithValues(string css, IEnumerable<(string Name, string Value)> theme, IEnumerable<(string Name, string Value)> light, IEnumerable<(string Name, string Value)> dark)
    {
        foreach (var (selector, values) in new[] { ("@theme", theme), (":root", light), (".dark", dark) })
        {
            var byName = values.GroupBy(v => v.Name).ToDictionary(v => v.Key, v => v.Last().Value);
            css = Regex.Replace(css, $@"^{Regex.Escape(selector)}(?: inline)?\s*\{{(?<body>[^}}]*)\}}", block => Declaration.Replace(block.Value, declaration =>
                byName.TryGetValue(declaration.Groups["name"].Value, out var value) ? $"{declaration.Groups["lead"].Value}{value};" : declaration.Value),
                RegexOptions.Multiline, TimeSpan.FromSeconds(1));
        }
        return css;
    }

    /// <summary>The custom properties a theme.css sets in every block of <paramref name="selector"/>, by name without the dashes.</summary>
    private static Dictionary<string, string> Declarations(string css, string selector)
    {
        var values = new Dictionary<string, string>();
        foreach (Match block in Regex.Matches(css, $@"^{Regex.Escape(selector)}(?: inline)?\s*\{{(?<body>[^}}]*)\}}", RegexOptions.Multiline, TimeSpan.FromSeconds(1)))
        {
            foreach (var declaration in Declaration.Matches(block.Groups["body"].Value).Select(match => match.Groups))
            {
                values[declaration["name"].Value] = Whitespace.Replace(declaration["value"].Value, " ").Trim();
            }
        }
        return values;
    }

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Whitespace { get; }

    [GeneratedRegex(@"(?<!heading )\bfont (?<title>[^,]+)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BodyFont { get; }

    [GeneratedRegex(@"\bheading font (?<title>[^,]+)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HeadingFont { get; }

    private const string DefaultSummary = "  Design tokens for Blazix components: style \"nova\", base color \"neutral\", theme \"neutral\", font Geist.\n";
    private const string HeaderEnd = "*/\n\n";
    private const string BodyRuleEnd = "    @apply bg-background text-foreground antialiased;\n  }\n";

    // The selector shadcn's create gives the pointer cursor.
    private const string PointerRule =
        "  button:not(:disabled),\n  [role=\"button\"]:not(:disabled) {\n    cursor: pointer;\n  }\n";

    private static string DefaultFontLines()
    {
        var geist = Fonts.Get("geist");
        return $"  {geist.Variable}: {geist.Family};\n  --font-heading: var({geist.Variable});\n";
    }

    private static Dictionary<string, string> Vars(JsonNode? node) =>
        node!.AsObject().ToDictionary(kv => kv.Key, kv => (string)kv.Value!);

    private static void Overlay(Dictionary<string, string> target, Dictionary<string, string> source)
    {
        foreach (var (key, value) in source)
        {
            target[key] = value;
        }
    }

    /// <summary>Sets the values of a block's custom properties. Each one the choices give must be in the block, and each in it given.</summary>
    private static string SetBlock(string css, string selector, Dictionary<string, string> vars)
    {
        var start = css.IndexOf($"\n{selector} {{\n", StringComparison.Ordinal);
        var end = start < 0 ? -1 : css.IndexOf("\n}\n", start, StringComparison.Ordinal);
        if (end < 0)
        {
            throw new CliException($"Setup/theme.css has no {selector} block");
        }
        var seen = new HashSet<string>();
        var block = Declaration.Replace(css[start..end], m =>
        {
            var name = m.Groups["name"].Value;
            if (!vars.TryGetValue(name, out var value))
            {
                throw new CliException($"Setup/theme.css's {selector} sets --{name}, which the theme has no value for");
            }
            seen.Add(name);
            return $"{m.Groups["lead"].Value}{value};";
        });
        var missing = vars.Keys.Where(k => !seen.Contains(k)).ToList();
        return missing.Count > 0
            ? throw new CliException($"Setup/theme.css's {selector} doesn't set {string.Join(", ", missing.Select(k => "--" + k))}")
            : css[..start] + block + css[end..];
    }

    private static string Replace(string css, string find, string replacement, string what)
    {
        var index = css.IndexOf(find, StringComparison.Ordinal);
        return index < 0 || css.IndexOf(find, index + 1, StringComparison.Ordinal) >= 0
            ? throw new CliException($"Setup/theme.css doesn't have {what} once")
            : css[..index] + replacement + css[(index + find.Length)..];
    }

    [GeneratedRegex(@"(?<lead>^\s*--(?<name>[a-z0-9-]+):\s*)(?<value>[^;]+);", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Declaration { get; }

    /// <summary>
    /// Whether the project's theme sets <c>--font-heading</c>, as theme.css does from this version on. The components mark
    /// their titles cn-font-heading, which add writes as font-heading when it does, and drops when it doesn't, as shadcn's
    /// add does: an earlier theme.css has no heading font.
    /// </summary>
    public static bool HasHeadingFont(Project styles) =>
        styles.Exists("Styles/theme.css") && styles.ReadText("Styles/theme.css").Contains("--font-heading:", StringComparison.Ordinal);

    public static string ResolveFontMarkers(string source, bool headingFont) =>
        headingFont ? HeadingMarker.Replace(source, "font-heading") : HeadingMarkerAndSpace.Replace(source, "");

    [GeneratedRegex(@"\bcn-font-heading\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HeadingMarker { get; }

    [GeneratedRegex(@"\bcn-font-heading\b ?", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HeadingMarkerAndSpace { get; }
}
