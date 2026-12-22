using Blazix.Cli;

namespace Blazix.Docs.Components.Create;

/// <summary>
/// The create page's choices, which its URL keeps as a preset code (<c>?preset=b0</c>), the same code shadcn's create
/// gives: a code from either works in the other, and <c>init --preset</c> takes it.
/// </summary>
public sealed record CreateParams(
    string Style, string BaseColor, string Theme, string ChartColor, string IconLibrary, string Font, string FontHeading,
    string Radius, string MenuAccent, string MenuColor, string Item)
{
    /// <summary>What init gives a project without options.</summary>
    public static readonly CreateParams Default =
        new("nova", "neutral", "neutral", "neutral", "lucide", "geist", "inherit", "default", "subtle", "default", "preview-02");

    /// <summary>The choices a preset code holds, which the pickers set and Shuffle picks.</summary>
    public static readonly IReadOnlyList<string> Keys =
        ["style", "baseColor", "theme", "chartColor", "iconLibrary", "font", "fontHeading", "radius", "menuAccent", "menuColor"];

    public string Get(string key) => key switch
    {
        "style" => Style,
        "baseColor" => BaseColor,
        "theme" => Theme,
        "chartColor" => ChartColor,
        "iconLibrary" => IconLibrary,
        "font" => Font,
        "fontHeading" => FontHeading,
        "radius" => Radius,
        "menuAccent" => MenuAccent,
        "menuColor" => MenuColor,
        "item" => Item,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, null),
    };

    /// <summary>The params with one choice changed, if it's one of its choices, and normalized.</summary>
    public CreateParams With(string key, string? value)
    {
        if (value is null || !Allows(key, value))
        {
            return this;
        }
        return Assign(key, value).Normalize();
    }

    private CreateParams Assign(string key, string value) => key switch
    {
        "style" => this with { Style = value },
        "baseColor" => this with { BaseColor = value },
        "theme" => this with { Theme = value },
        "chartColor" => this with { ChartColor = value },
        "iconLibrary" => this with { IconLibrary = value },
        "font" => this with { Font = value },
        "fontHeading" => this with { FontHeading = value },
        "radius" => this with { Radius = value },
        "menuAccent" => this with { MenuAccent = value },
        "menuColor" => this with { MenuColor = value },
        "item" => this with { Item = value },
        _ => this,
    };

    public static bool IsTranslucent(string menuColor) => PresetCode.IsTranslucent(menuColor);

    /// <summary>As shadcn's create keeps them (see <see cref="PresetCode.Normalize"/>), and with a theme and a chart color
    /// the base color takes.</summary>
    private CreateParams Normalize()
    {
        var choices = Keys.ToDictionary(key => key, Get);
        PresetCode.Normalize(choices);
        var p = this;
        foreach (var (key, value) in choices)
        {
            p = p.Assign(key, value);
        }
        var themes = CreateModel.ThemesFor(p.BaseColor).Select(c => c.Value).ToList();
        if (!themes.Contains(p.Theme))
        {
            p = p with { Theme = p.BaseColor };
        }
        if (!themes.Contains(p.ChartColor))
        {
            p = p with { ChartColor = p.BaseColor };
        }
        return p;
    }

    private static bool Allows(string key, string value) => key switch
    {
        "style" => CreateModel.Styles.Any(s => s.Value == value),
        "baseColor" => CreateModel.BaseColors.Any(c => c.Value == value),
        "theme" or "chartColor" => CreateModel.Colors.Any(c => c.Value == value),
        "iconLibrary" => CreateModel.IconLibraries.Any(o => o.Value == value),
        "font" => CreateModel.FindFont(value) is not null,
        "fontHeading" => value == "inherit" || CreateModel.FindFont(value) is not null,
        "radius" => CreateModel.Radii.Any(o => o.Value == value),
        "menuAccent" => CreateModel.MenuAccents.Any(o => o.Value == value),
        "menuColor" => CreateModel.MenuColors.Any(o => o.Value == value),
        "item" => CreateModel.Items.Any(o => o.Value == value),
        _ => false,
    };

    /// <summary>The params a URL's query gives: its preset code's, and its item; the defaults for what it doesn't.</summary>
    public static CreateParams Parse(Func<string, string?> query)
    {
        var p = query("preset") is { } code && Decode(code) is { } decoded ? decoded : Default;
        return p.With("item", query("item"));
    }

    /// <summary>
    /// The preset code someone pasted, as shadcn's Open Preset takes it: the code alone, or the CLI's
    /// <c>--preset</c> flag with it. Null when it isn't a code.
    /// </summary>
    public static string? ParsePresetInput(string input)
    {
        var text = input.Trim();
        if (text.StartsWith("--preset", StringComparison.OrdinalIgnoreCase) && text.Length > 8 && char.IsWhiteSpace(text[8]))
        {
            text = text[8..].Trim();
        }
        return text.Length > 0 && Decode(text) is not null ? text : null;
    }

    /// <summary>The query string that keeps the params: the preset code, and the item when it isn't the default.</summary>
    public string Query() => $"?preset={Encode()}" + (Item == Default.Item ? "" : $"&item={Item}");

    /// <summary>The params' preset code: a "b" code, as shadcn's create writes them.</summary>
    public string Encode() => PresetCode.Encode(Get);

    /// <summary>The params a preset code holds, normalized, with the default item; null when it isn't one.</summary>
    public static CreateParams? Decode(string code)
    {
        if (PresetCode.Decode(code) is not { } choices)
        {
            return null;
        }
        var p = Default;
        foreach (var (key, value) in choices)
        {
            p = p.Set(key, value);
        }
        return p.Normalize();
    }

    // A decoded choice, when Blazix has it (it has no gray base color): the default's otherwise.
    private CreateParams Set(string key, string value) => Allows(key, value) ? Assign(key, value) : this;
}
