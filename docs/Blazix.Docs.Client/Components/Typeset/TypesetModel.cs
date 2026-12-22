using System.Text.Json.Nodes;
using Blazix.Docs.Components.Docs;

namespace Blazix.Docs.Components.Typeset;

/// <summary>A font the builder offers, from src/Blazix.Registry/Setup/fonts.json (the fonts <c>blazix fonts</c> installs).</summary>
/// <param name="Family">Its CSS family with the generic fallback, as Fontsource names it: <c>'Inter Variable', sans-serif</c>.</param>
/// <param name="Stylesheet">Its Fontsource package's index.css on jsDelivr, which the preview loads: the files the CLI installs.</param>
public sealed record TypesetFont(string Id, string Label, string Type, string Family, string Stylesheet);

/// <summary>One choice of a picker: the value in the URL and what the picker shows.</summary>
public sealed record TypesetOption(string Value, string Label);

/// <summary>
/// The builder's choices, as the URL keeps them (shadcn's typeset search params): the fonts, the rhythm, the measure and
/// the specimen shown. A value the builder doesn't offer reads as the default.
/// </summary>
public sealed record TypesetParams(string Body, string Heading, string Mono, string Scale, string Measure, string Flow, string Leading, string Item)
{
    public static readonly TypesetParams Default = new("geist", "inherit", "geist-mono", "15", "80", "1.25em", "1.75", "docs");

    /// <summary>The params in the URL's order, by their query names.</summary>
    public static readonly IReadOnlyList<string> Keys = ["body", "heading", "mono", "scale", "measure", "flow", "leading", "item"];

    public string Get(string key) => key switch
    {
        "body" => Body,
        "heading" => Heading,
        "mono" => Mono,
        "scale" => Scale,
        "measure" => Measure,
        "flow" => Flow,
        "leading" => Leading,
        "item" => Item,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, null),
    };

    /// <summary>These params with one value changed, if the builder offers that value; otherwise these params.</summary>
    public TypesetParams With(string key, string? value)
    {
        if (value is null || !TypesetModel.Allows(key, value))
        {
            return this;
        }
        return key switch
        {
            "body" => this with { Body = value },
            "heading" => this with { Heading = value },
            "mono" => this with { Mono = value },
            "scale" => this with { Scale = value },
            "measure" => this with { Measure = value },
            "flow" => this with { Flow = value },
            "leading" => this with { Leading = value },
            "item" => this with { Item = value },
            _ => this,
        };
    }

    /// <summary>The params a query string gives, each one checked; the rest are the defaults.</summary>
    public static TypesetParams Parse(Func<string, string?> query) =>
        Keys.Aggregate(Default, (current, key) => current.With(key, query(key)));

    /// <summary>The query string for these params, without the defaults (as nuqs leaves them out): "" for all defaults.</summary>
    public string Query()
    {
        var pairs = Keys.Where(key => Get(key) != Default.Get(key)).Select(key => $"{key}={Uri.EscapeDataString(Get(key))}").ToList();
        return pairs.Count == 0 ? "" : "?" + string.Join('&', pairs);
    }
}

/// <summary>What the builder offers: shadcn's typeset lib/search-params.ts and lib/fonts.ts.</summary>
public static class TypesetModel
{
    public static readonly IReadOnlyList<TypesetOption> Sizes = [new("14", "14px"), new("15", "15px"), new("16", "16px"), new("18", "18px")];

    public static readonly IReadOnlyList<TypesetOption> Leadings = [new("1.6", "Tight (1.6)"), new("1.75", "Regular (1.75)"), new("1.9", "Loose (1.9)")];

    public static readonly IReadOnlyList<TypesetOption> Flows = [new("1em", "Compact (1em)"), new("1.25em", "Regular (1.25em)"), new("2em", "Airy (2em)")];

    /// <summary>The measure in characters, and the width that gives at the preview's size.</summary>
    public static readonly IReadOnlyList<(TypesetOption Option, string Width)> Measures =
    [
        (new TypesetOption("60", "60ch"), "28em"),
        (new TypesetOption("70", "70ch"), "33em"),
        (new TypesetOption("80", "80ch"), "37em"),
        (new TypesetOption("90", "90ch"), "42em"),
    ];

    /// <summary>The specimens, as the toolbar numbers them (shadcn's CONTENT_OPTIONS).</summary>
    public static readonly IReadOnlyList<TypesetOption> Items =
        [new("docs", "Docs"), new("chat", "Chat"), new("article", "Article"), new("changelog", "Changelog"), new("notes", "Notes")];

    // Display faces that read poorly as body text stay out of the typeset, as shadcn's.
    private static readonly string[] Excluded = ["instrument-serif", "eb-garamond", "playfair-display"];

    /// <summary>fonts.json's fonts in its order, which is shadcn's FONT_DEFINITIONS': the ones create offers.</summary>
    public static readonly IReadOnlyList<TypesetFont> AllFonts = LoadFonts();

    /// <summary>The fonts without the display faces: the ones the typeset builder offers.</summary>
    public static readonly IReadOnlyList<TypesetFont> Fonts = [.. AllFonts.Where(font => !Excluded.Contains(font.Id))];

    public static TypesetFont? FindFont(string? id) => Fonts.FirstOrDefault(font => font.Id == id);

    public static string MeasureWidth(string measure) => Measures.First(m => m.Option.Value == measure).Width;

    public static bool Allows(string key, string value) => key switch
    {
        "body" or "mono" => FindFont(value) is not null,
        "heading" => value == "inherit" || FindFont(value) is not null,
        "scale" => Sizes.Any(o => o.Value == value),
        "measure" => Measures.Any(m => m.Option.Value == value),
        "flow" => Flows.Any(o => o.Value == value),
        "leading" => Leadings.Any(o => o.Value == value),
        "item" => Items.Any(o => o.Value == value),
        _ => false,
    };

    private static List<TypesetFont> LoadFonts()
    {
        var fonts = JsonNode.Parse(Sources.SetupFile("fonts.json") ?? throw new InvalidOperationException("fonts.json isn't embedded"))!["fonts"]!.AsObject();
        return
        [
            .. fonts.Select(kv =>
            {
                var font = kv.Value!;
                var package = (string)font["package"]!;
                var version = (string)font["version"]!;
                return new TypesetFont(kv.Key, (string)font["title"]!, (string)font["type"]!, (string)font["family"]!,
                    $"https://cdn.jsdelivr.net/npm/{package}@{version}/index.css");
            }),
        ];
    }
}
