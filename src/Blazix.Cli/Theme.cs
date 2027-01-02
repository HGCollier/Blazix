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
        var menuAccent = PickMenuAccent(options.MenuAccent ?? defaults.MenuAccent);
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

    public static string Pick(string value, IEnumerable<string> allowed, string what, string context = "")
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
        var (light, dark) = Colors(choices.BaseColor, choices.Theme, choices.ChartColor, choices.MenuAccent == "bold");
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

    /// <summary>The tokens' light and dark values: the base color's, the theme's over them, and the chart color's chart-1 to chart-5.</summary>
    private static (Dictionary<string, string> Light, Dictionary<string, string> Dark) Colors(string baseColor, string theme, string chartColor, bool boldAccent)
    {
        return (Mode("light"), Mode("dark"));

        Dictionary<string, string> Mode(string mode)
        {
            var vars = Vars(BaseColors[baseColor]![mode]);
            if (theme != baseColor)
            {
                Overlay(vars, Vars(Themes[theme]![mode]));
            }
            var chart = chartColor == baseColor ? BaseColors[baseColor]! : Themes[chartColor]!;
            for (var i = 1; i <= 5; i++)
            {
                vars[$"chart-{i}"] = (string)chart[mode]![$"chart-{i}"]!;
            }
            if (boldAccent)
            {
                vars["accent"] = vars["primary"];
                vars["accent-foreground"] = vars["primary-foreground"];
            }
            return vars;
        }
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
        css = css.ReplaceLineEndings("\n");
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

    /// <param name="Changed">How many values changed, light and dark mode together.</param>
    /// <param name="Skipped">The variables left as they are, without their dashes, and the rule each is in: :root or .dark.</param>
    public sealed record BaseColorChange(string Stylesheet, int Changed, IReadOnlyList<(string Name, string Selector)> Skipped);

    /// <summary>
    /// The stylesheet with the values of base color <paramref name="from"/> changed to <paramref name="to"/>'s, as init would
    /// have written them. The theme's own colors stay, and a variable that's gone, or has another value, is listed as skipped.
    /// </summary>
    public static BaseColorChange WithBaseColor(string css, string from, string to, bool boldAccent)
    {
        // A primary color of the app's own is no theme's: it counts as an edit of the base color's.
        var detected = Detect(css, from);
        var theme = detected.Theme ?? from;
        var chartColor = detected.ChartColor ?? theme;
        var source = Colors(from, theme, chartColor, boldAccent);
        var target = Colors(to, theme == from ? to : theme, chartColor == from ? to : chartColor, boldAccent);
        var skipped = new List<(string Name, string Selector)>();
        var light = Changes(source.Light, target.Light, ":root");
        var dark = Changes(source.Dark, target.Dark, ".dark");
        return new BaseColorChange(WithHeaderBaseColor(WithValues(css, [], light, dark), from, to), light.Count + dark.Count, skipped);

        List<(string Name, string Value)> Changes(Dictionary<string, string> before, Dictionary<string, string> after, string selector)
        {
            var current = Declarations(css, selector);
            var changes = new List<(string Name, string Value)>();
            foreach (var (name, value) in after.Where(v => v.Value != before[v.Key] && v.Value != current.GetValueOrDefault(v.Key)))
            {
                if (current.GetValueOrDefault(name) == before[name])
                {
                    changes.Add((name, value));
                }
                else
                {
                    skipped.Add((name, selector));
                }
            }
            return changes;
        }
    }

    /// <summary>The header's summary with the new base color, and theme and chart color where they were the base color's own.</summary>
    private static string WithHeaderBaseColor(string css, string from, string to) =>
        HeaderSummary.Replace(css, summary => summary.Value.Replace($"\"{from}\"", $"\"{to}\"", StringComparison.Ordinal), 1);

    /// <summary>A name <see cref="BaseColorNames"/> has, or an error that lists them.</summary>
    public static string PickBaseColor(string name) => Pick(name, BaseColorNames, "base color");

    /// <summary>A menu accent, or an error that lists them.</summary>
    public static string PickMenuAccent(string name) => Pick(name, MenuAccents, "menu accent");

    /// <summary>
    /// The stylesheet with another body font, in the places init writes one: its token takes the old one's place, html uses it,
    /// and the headings do if they followed the body. Null when the stylesheet isn't laid out as init's.
    /// </summary>
    public static string? WithBodyFont(string css, string variable, string family, string title)
    {
        var html = HtmlFont.Match(css);
        var old = html.Groups["font"].Value;
        if (!html.Success || !Sets(css, "@theme", old))
        {
            return null;
        }
        css = HtmlFont.Replace(css, m => $"{m.Groups["lead"].Value}{variable};", 1);
        if (!Sets(css, "@theme", variable))
        {
            css = Regex.Replace(css, $@"(?<=^\s*--){Regex.Escape(old)}(?=:)", variable, RegexOptions.Multiline, TimeSpan.FromSeconds(1));
        }
        var values = new List<(string Name, string Value)> { (variable, family) };
        if (Declarations(css, "@theme").GetValueOrDefault("font-heading") == $"var(--{old})")
        {
            values.Add(("font-heading", $"var(--{variable})"));
        }
        return WithHeader(WithValues(css, values, [], []), BodyFontPart, $"font {title}");
    }

    /// <summary>The stylesheet with another font for the components' titles. Its theme has to set --font-heading.</summary>
    public static string WithHeadingFont(string css, string family, string title)
    {
        css = WithValues(css, [("font-heading", family)], [], []);
        return HeaderSummary.Match(css) is { Success: true } summary && HeadingFontPart.IsMatch(summary.Value)
            ? WithHeader(css, HeadingFontPart, $"heading font {title}")
            : WithHeader(css, BodyFontPart, $"$0, heading font {title}");
    }

    private static string WithHeader(string css, Regex part, string replacement) =>
        HeaderSummary.Replace(css, summary => part.Replace(summary.Value, replacement, 1), 1);

    /// <summary>The stylesheet with an @import, after the ones it has, or else after its header comment.</summary>
    public static string WithImport(string css, string import)
    {
        if (css.Contains(import, StringComparison.Ordinal))
        {
            return css;
        }
        var newline = css.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = css.ReplaceLineEndings("\n").Split('\n').ToList();
        var last = lines.FindLastIndex(line => line.StartsWith("@import", StringComparison.Ordinal));
        if (last >= 0)
        {
            lines.Insert(last + 1, import);
        }
        else
        {
            var header = css.StartsWith("/*", StringComparison.Ordinal) ? lines.FindIndex(line => line.Contains("*/", StringComparison.Ordinal)) + 1 : 0;
            lines.InsertRange(header, header == 0 ? [import, ""] : ["", import]);
        }
        return string.Join(newline, lines);
    }

    /// <summary>Whether init or apply gave buttons a pointer cursor.</summary>
    public static bool HasPointer(string css) => css.ReplaceLineEndings("\n").Contains(PointerRule, StringComparison.Ordinal);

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

    [GeneratedRegex(@"Design tokens for Blazix components:[^.]*\.\r?\n", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HeaderSummary { get; }

    [GeneratedRegex(@"(?<!heading )\bfont [^,.]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BodyFontPart { get; }

    [GeneratedRegex(@"\bheading font [^,.]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HeadingFontPart { get; }

    [GeneratedRegex(@"(?<lead>^\s*html\s*\{\s*@apply )(?<font>font-(?:sans|serif|mono));", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HtmlFont { get; }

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
