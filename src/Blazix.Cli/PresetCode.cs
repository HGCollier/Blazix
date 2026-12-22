// The CLI and the docs both compile this file, and each uses only part of it.
// ReSharper disable UnusedMember.Global, MemberCanBePrivate.Global
namespace Blazix.Cli;

/// <summary>
/// shadcn's preset codes (packages/registry/src/preset/preset.ts at c666d3c): each choice's index in its list, bit-packed
/// in a fixed order, in base62 after a version letter. A code from shadcn's create works with Blazix's, and the
/// other way round. init --preset and apply read them, and the docs' create page (which compiles this file too) writes
/// them, so a code means the same to both.
/// </summary>
internal static class PresetCode
{
    // Never reorder the lists: a code is indexes into them. Some values aren't Blazix's (the gray base color): the reader
    // of a code decides what it takes instead.
    private static readonly string[] StyleValues = ["nova", "vega", "maia", "lyra", "mira", "luma", "sera", "rhea"];
    private static readonly string[] BaseColorValues = ["neutral", "stone", "zinc", "gray", "mauve", "olive", "mist", "taupe"];

    private static readonly string[] ThemeValues =
    [
        "neutral", "stone", "zinc", "gray", "amber", "blue", "cyan", "emerald", "fuchsia", "green", "indigo", "lime", "orange", "pink", "purple",
        "red", "rose", "sky", "teal", "violet", "yellow", "mauve", "olive", "mist", "taupe",
    ];

    // Font Awesome is Blazix's, after shadcn's five: shadcn's create reads its index as its list's first, Lucide.
    private static readonly string[] IconLibraryValues = ["lucide", "hugeicons", "tabler", "phosphor", "remixicon", "fontawesome"];

    private static readonly string[] FontValues =
    [
        "inter", "noto-sans", "nunito-sans", "figtree", "roboto", "raleway", "dm-sans", "public-sans", "outfit", "jetbrains-mono", "geist",
        "geist-mono", "lora", "merriweather", "playfair-display", "noto-serif", "roboto-slab", "oxanium", "manrope", "space-grotesk",
        "montserrat", "ibm-plex-sans", "source-sans-3", "instrument-sans", "eb-garamond", "instrument-serif",
    ];

    private static readonly string[] FontHeadingValues = ["inherit", .. FontValues];
    private static readonly string[] RadiusValues = ["default", "none", "small", "medium", "large"];
    private static readonly string[] MenuAccentValues = ["subtle", "bold"];

    // StyleMarkers.MenuColors, which the docs' client can't see.
    private static readonly string[] MenuColorValues = ["default", "inverted", "default-translucent", "inverted-translucent"];

    private static readonly (string Key, string[] Values, int Bits)[] FieldsV1 =
    [
        ("menuColor", MenuColorValues, 3), ("menuAccent", MenuAccentValues, 3), ("radius", RadiusValues, 4), ("font", FontValues, 6),
        ("iconLibrary", IconLibraryValues, 6), ("theme", ThemeValues, 6), ("baseColor", BaseColorValues, 6), ("style", StyleValues, 6),
    ];

    private static readonly (string Key, string[] Values, int Bits)[] FieldsV2 =
        [.. FieldsV1, ("chartColor", ThemeValues, 6), ("fontHeading", FontHeadingValues, 5)];

    // The chart colors base-color themes had before "b" codes, which an "a" code's base-color theme gets.
    private static readonly Dictionary<string, string> V1ChartColors = new()
    {
        ["neutral"] = "blue", ["stone"] = "lime", ["zinc"] = "amber", ["mauve"] = "emerald", ["olive"] = "violet", ["mist"] = "rose", ["taupe"] = "cyan",
    };

    private const string Base62 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    /// <summary>
    /// shadcn's named presets (packages/shadcn/src/preset/defaults.ts), as codes: each style with the icons and fonts it
    /// comes with. <c>init --preset lyra</c> takes one by name, as shadcn's does.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Named = new Dictionary<string, string>
    {
        ["nova"] = "b2fA", ["vega"] = "bIkeymG", ["maia"] = "bbVKFP6", ["lyra"] = "buFznsW", ["mira"] = "b1D0eCA4", ["luma"] = "b1VlIttI",
        ["sera"] = "b4xFeBLg4O", ["rhea"] = "b27GcrRo",
    };

    /// <summary>The code for the choices (a "b" code, as shadcn's create writes them). A value it doesn't know encodes as the first in its list.</summary>
    public static string Encode(Func<string, string> choice)
    {
        long bits = 0;
        var offset = 0;
        foreach (var (key, values, width) in FieldsV2)
        {
            bits += (long)Math.Max(Array.IndexOf(values, choice(key)), 0) << offset;
            offset += width;
        }
        var digits = new Stack<char>();
        do
        {
            digits.Push(Base62[(int)(bits % 62)]);
            bits /= 62;
        } while (bits > 0);
        return "b" + string.Concat(digits);
    }

    /// <summary>The choices a code holds, as they're packed: not normalized (see <see cref="Normalize"/>). Null when it isn't a code.</summary>
    public static Dictionary<string, string>? Decode(string code)
    {
        if (code.Length is < 2 or > 10 || code[0] is not ('a' or 'b'))
        {
            return null;
        }
        long bits = 0;
        foreach (var digit in code[1..].Select(c => Base62.IndexOf(c, StringComparison.Ordinal)))
        {
            if (digit < 0)
            {
                return null;
            }
            bits = bits * 62 + digit;
        }
        var choices = new Dictionary<string, string>();
        var offset = 0;
        foreach (var (key, values, width) in code[0] == 'a' ? FieldsV1 : FieldsV2)
        {
            var index = (int)((bits >> offset) & ((1L << width) - 1));
            choices[key] = index < values.Length ? values[index] : values[0];
            offset += width;
        }
        if (code[0] != 'a')
        {
            return choices;
        }
        choices["fontHeading"] = "inherit";
        choices["chartColor"] = V1ChartColors.GetValueOrDefault(choices["theme"], choices["theme"]);
        return choices;
    }

    /// <summary>
    /// The code a preset names: a code, a style's name (<see cref="Named"/>), or a URL with a <c>preset</c> in its query
    /// (the create page's). Null when it's none of those.
    /// </summary>
    public static string? Resolve(string preset)
    {
        var text = preset.Trim();
        if (Named.TryGetValue(text.ToLowerInvariant(), out var named))
        {
            return named;
        }
        if (Uri.TryCreate(text, UriKind.Absolute, out var url) && url.Scheme is "http" or "https")
        {
            text = url.Query.TrimStart('?').Split('&')
                .Select(pair => pair.Split('=', 2))
                .Where(parts => parts[0] == "preset" && parts.Length == 2)
                .Select(parts => Uri.UnescapeDataString(parts[1]))
                .FirstOrDefault() ?? "";
        }
        return Decode(text) is null ? null : text;
    }

    public static bool IsTranslucent(string menuColor) => menuColor is "default-translucent" or "inverted-translucent";

    /// <summary>
    /// The choices as shadcn's create keeps them (design-system-provider.tsx, menu-picker.tsx): Lyra and Sera are square,
    /// so their radius is none; Rhea has no large radius, so it's the default; a translucent menu takes the subtle accent;
    /// and a heading in the body's font inherits it.
    /// </summary>
    public static void Normalize(IDictionary<string, string> choices)
    {
        choices["radius"] = (choices["style"], choices["radius"]) switch
        {
            ("lyra" or "sera", _) => "none",
            ("rhea", "large") => "default",
            var (_, radius) => radius,
        };
        if (IsTranslucent(choices["menuColor"]))
        {
            choices["menuAccent"] = "subtle";
        }
        if (choices["fontHeading"] == choices["font"])
        {
            choices["fontHeading"] = "inherit";
        }
    }
}
