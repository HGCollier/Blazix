using System.Text.Json.Nodes;
using Blazix.Docs.Components.Docs;
using Blazix.Docs.Components.Typeset;

namespace Blazix.Docs.Components.Create;

/// <summary>A choice of a picker on the create page: its value, as the URL and the CLI take it, and its name.</summary>
public sealed record CreateOption(string Value, string Label);

/// <summary>A style, with shadcn's glyph for it: the inside of a 24 by 24 SVG.</summary>
public sealed record CreateStyleOption(string Value, string Label, string Glyph);

/// <summary>A base color or a theme of themes.json: its name, and its light and dark tokens.</summary>
public sealed record CreateColor(string Value, string Label, bool IsBaseColor, IReadOnlyDictionary<string, string> Light,
    IReadOnlyDictionary<string, string> Dark);

/// <summary>
/// What the create page offers (shadcn's registry/config and create/lib), and the colors as themes.json has them, which
/// is what init writes.
/// </summary>
public static class CreateModel
{
    public static readonly IReadOnlyList<CreateStyleOption> Styles =
    [
        new("vega", "Vega",
            """<path d="M2.5 12C2.5 7.52166 2.5 5.28249 3.89124 3.89124C5.28249 2.5 7.52166 2.5 12 2.5C16.4783 2.5 18.7175 2.5 20.1088 3.89124C21.5 5.28249 21.5 7.52166 21.5 12C21.5 16.4783 21.5 18.7175 20.1088 20.1088C18.7175 21.5 16.4783 21.5 12 21.5C7.52166 21.5 5.28249 21.5 3.89124 20.1088C2.5 18.7175 2.5 16.4783 2.5 12Z" stroke="currentColor" stroke-width="2"></path>"""),
        new("nova", "Nova",
            """<path d="M2 12C2 9.19974 2 7.79961 2.54497 6.73005C3.02433 5.78924 3.78924 5.02433 4.73005 4.54497C5.79961 4 7.19974 4 10 4H14C16.8003 4 18.2004 4 19.27 4.54497C20.2108 5.02433 20.9757 5.78924 21.455 6.73005C22 7.79961 22 9.19974 22 12C22 14.8003 22 16.2004 21.455 17.27C20.9757 18.2108 20.2108 18.9757 19.27 19.455C18.2004 20 16.8003 20 14 20H10C7.19974 20 5.79961 20 4.73005 19.455C3.78924 18.9757 3.02433 18.2108 2.54497 17.27C2 16.2004 2 14.8003 2 12Z" stroke="currentColor" stroke-width="2" stroke-linejoin="round"></path>"""),
        new("maia", "Maia",
            """<circle cx="12" cy="12" r="10" stroke="currentColor" stroke-width="2" stroke-linejoin="round"></circle>"""),
        new("lyra", "Lyra",
            """<path d="M7.84308 3.80211C9.8718 2.6007 10.8862 2 12 2C13.1138 2 14.1282 2.6007 16.1569 3.80211L16.8431 4.20846C18.8718 5.40987 19.8862 6.01057 20.4431 7C21 7.98943 21 9.19084 21 11.5937V12.4063C21 14.8092 21 16.0106 20.4431 17C19.8862 17.9894 18.8718 18.5901 16.8431 19.7915L16.1569 20.1979C14.1282 21.3993 13.1138 22 12 22C10.8862 22 9.8718 21.3993 7.84308 20.1979L7.15692 19.7915C5.1282 18.5901 4.11384 17.9894 3.55692 17C3 16.0106 3 14.8092 3 12.4063V11.5937C3 9.19084 3 7.98943 3.55692 7C4.11384 6.01057 5.1282 5.40987 7.15692 4.20846L7.84308 3.80211Z" stroke="currentColor" stroke-width="2"></path>"""),
        new("mira", "Mira",
            """<path d="M5.92089 5.92089C8.15836 3.68342 9.2771 2.56468 10.5857 2.19562C11.5105 1.93479 12.4895 1.93479 13.4143 2.19562C14.7229 2.56468 15.8416 3.68342 18.0791 5.92089C20.3166 8.15836 21.4353 9.2771 21.8044 10.5857C22.0652 11.5105 22.0652 12.4895 21.8044 13.4143C21.4353 14.7229 20.3166 15.8416 18.0791 18.0791C15.8416 20.3166 14.7229 21.4353 13.4143 21.8044C12.4895 22.0652 11.5105 22.0652 10.5857 21.8044C9.2771 21.4353 8.15836 20.3166 5.92089 18.0791C3.68342 15.8416 2.56468 14.7229 2.19562 13.4143C1.93479 12.4895 1.93479 11.5105 2.19562 10.5857C2.56468 9.2771 3.68342 8.15836 5.92089 5.92089Z" stroke="currentColor" stroke-width="2" stroke-linejoin="round"></path>"""),
        new("luma", "Luma",
            """<path d="M2 12C2 8.134 5.134 5 9 5H15C18.866 5 22 8.134 22 12C22 15.866 18.866 19 15 19H9C5.134 19 2 15.866 2 12Z" stroke="currentColor" stroke-width="2" stroke-linejoin="round"></path>"""),
        new("sera", "Sera",
            """<rect x="3" y="3" width="18" height="18" stroke="currentColor" stroke-width="2"></rect>"""),
        new("rhea", "Rhea",
            """<path d="M3 12C3 9.79086 4.79086 8 7 8H17C19.2091 8 21 9.79086 21 12C21 14.2091 19.2091 16 17 16H7C4.79086 16 3 14.2091 3 12Z" stroke="currentColor" stroke-width="2" stroke-linejoin="round"></path>"""),
    ];

    /// <summary>The icon libraries shadcn's presets can name, in its order. Blazix's Font Awesome isn't one.</summary>
    public static readonly IReadOnlyList<CreateOption> IconLibraries =
    [
        new("lucide", "Lucide"), new("tabler", "Tabler Icons"), new("hugeicons", "HugeIcons"), new("phosphor", "Phosphor Icons"),
        new("remixicon", "Remix Icon"), new("fontawesome", "Font Awesome"),
    ];

    public static readonly IReadOnlyList<CreateOption> Radii =
        [new("default", "Default"), new("none", "None"), new("small", "Small"), new("medium", "Medium"), new("large", "Large")];

    public static readonly IReadOnlyList<CreateOption> MenuAccents = [new("subtle", "Subtle"), new("bold", "Bold")];

    public static readonly IReadOnlyList<CreateOption> MenuColors =
        [new("default", "Default"), new("inverted", "Inverted"), new("default-translucent", "Default Translucent"), new("inverted-translucent", "Inverted Translucent")];

    /// <summary>The previews: shadcn's create blocks.</summary>
    public static readonly IReadOnlyList<CreateOption> Items = [new("preview-02", "Preview")];

    private static readonly Lazy<JsonObject> Catalog = new(() =>
        JsonNode.Parse(Sources.SetupFile("themes.json") ?? throw new InvalidOperationException("themes.json isn't embedded"))!.AsObject());

    /// <summary>The base colors, then the themes, in themes.json's order.</summary>
    public static readonly IReadOnlyList<CreateColor> Colors = LoadColors();

    public static IEnumerable<CreateColor> BaseColors => Colors.Where(c => c.IsBaseColor);

    /// <summary>The themes and chart colors a base color takes: its own, and the colored ones.</summary>
    public static IEnumerable<CreateColor> ThemesFor(string baseColor) => Colors.Where(c => c.Value == baseColor || !c.IsBaseColor);

    public static CreateColor Color(string name) => Colors.First(c => c.Value == name);

    /// <summary>A radius's value, or null for the theme's own.</summary>
    private static string? RadiusValue(string radius) => (string?)Catalog.Value["radii"]![radius];

    private static TypesetFont Font(string id) => FindFont(id) ?? TypesetModel.AllFonts[0];

    public static TypesetFont? FindFont(string id) => TypesetModel.AllFonts.FirstOrDefault(font => font.Id == id);

    private static List<CreateColor> LoadColors()
    {
        return
        [
            .. Catalog.Value["baseColors"]!.AsObject().Select(kv => new CreateColor(kv.Key, (string)kv.Value!["title"]!, true, Vars(kv.Value["light"]), Vars(kv.Value["dark"]))),
            .. Catalog.Value["themes"]!.AsObject().Select(kv => new CreateColor(kv.Key, (string)kv.Value!["title"]!, false, Vars(kv.Value["light"]), Vars(kv.Value["dark"]))),
        ];

        static Dictionary<string, string> Vars(JsonNode? node) => node!.AsObject().ToDictionary(kv => kv.Key, kv => (string)kv.Value!);
    }

    /// <summary>The preview's theme: the tokens init writes into Styles/theme.css, with the fonts.</summary>
    public static string ThemeCss(CreateParams p)
    {
        var (light, dark) = Tokens(p);
        var body = Font(p.Font).Family;
        var heading = p.FontHeading == "inherit" ? body : Font(p.FontHeading).Family;
        light["font-sans"] = body;
        light["font-heading"] = heading;
        // The frame's <body> carries the site's own tokens (App.razor), so the rules name it too, to outrank them.
        return $":root, :root body {{ {Declarations(light)} }}\n.dark, .dark body {{ {Declarations(dark)} }}\n";
    }

    /// <summary>The :root and .dark rules init writes into Styles/theme.css for the choices (the CLI's Theme.Css).</summary>
    public static string TokensCss(CreateParams p)
    {
        var (light, dark) = Tokens(p);
        return $":root {{\n{Lines(light)}}}\n\n.dark {{\n{Lines(dark)}}}";

        static string Lines(Dictionary<string, string> vars) => string.Concat(vars.Select(kv => $"  --{kv.Key}: {kv.Value};\n"));
    }

    // As shadcn's create builds them: the base color's tokens, then the theme's over them, then the chart color's chart-1
    // to chart-5; a bold menu accent makes accent the primary color.
    private static (Dictionary<string, string> Light, Dictionary<string, string> Dark) Tokens(CreateParams p)
    {
        var baseColor = Color(p.BaseColor);
        var light = new Dictionary<string, string>(baseColor.Light);
        var dark = new Dictionary<string, string>(baseColor.Dark);
        if (p.Theme != p.BaseColor)
        {
            foreach (var (key, value) in Color(p.Theme).Light)
            {
                light[key] = value;
            }
            foreach (var (key, value) in Color(p.Theme).Dark)
            {
                dark[key] = value;
            }
        }
        var chart = Color(p.ChartColor);
        for (var i = 1; i <= 5; i++)
        {
            light[$"chart-{i}"] = chart.Light[$"chart-{i}"];
            dark[$"chart-{i}"] = chart.Dark[$"chart-{i}"];
        }
        if (p.MenuAccent == "bold")
        {
            foreach (var vars in new[] { light, dark })
            {
                vars["accent"] = vars["primary"];
                vars["accent-foreground"] = vars["primary-foreground"];
            }
        }
        if (RadiusValue(p.Radius) is { } radius)
        {
            light["radius"] = radius;
        }
        return (light, dark);
    }

    private static string Declarations(Dictionary<string, string> vars) => string.Join(" ", vars.Select(kv => $"--{kv.Key}: {kv.Value};"));
}
