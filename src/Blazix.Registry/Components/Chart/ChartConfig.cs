using Microsoft.AspNetCore.Components;

namespace Blazix.Registry;

/// <summary>
/// A chart's series, by data key (or name): their labels, icons and colors. <see cref="ChartContainer"/> turns each
/// color into a <c>--color-{key}</c> CSS variable, so series can use <c>Fill="var(--color-desktop)"</c>.
/// </summary>
public sealed class ChartConfig() : Dictionary<string, ChartConfigItem>(StringComparer.Ordinal);

/// <summary>One series in a <see cref="ChartConfig"/>.</summary>
public sealed class ChartConfigItem
{
    /// <summary>The series' name in the tooltip and legend.</summary>
    public string? Label { get; init; }

    /// <summary>An icon shown instead of the color swatch in the tooltip and legend.</summary>
    public RenderFragment? Icon { get; init; }

    /// <summary>The color in both themes.</summary>
    public string? Color { get; init; }

    /// <summary>The color in the light theme, with <see cref="DarkColor"/> for the dark one. Overrides <see cref="Color"/>.</summary>
    public string? LightColor { get; init; }

    /// <summary>The color in the dark theme (under <c>.dark</c>).</summary>
    public string? DarkColor { get; init; }
}
