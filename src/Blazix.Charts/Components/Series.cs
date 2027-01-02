using System.Diagnostics.CodeAnalysis;
using Blazix.Charts.Core;
using Microsoft.AspNetCore.Components;

namespace Blazix.Charts;

/// <summary>What every series (area, bar, line, pie, radar, radial bar) has.</summary>
public abstract class SeriesBase : ChartElementWithChildren
{
    private static long _ids;

    /// <summary>The field of each data point the series draws.</summary>
    [Parameter] public string? DataKey { get; set; }

    /// <summary>Reads the series' value from a data point, instead of <see cref="DataKey"/>.</summary>
    [Parameter] public Func<object?, object?>? DataKeySelector { get; set; }

    /// <summary>The name in the tooltip and legend. Defaults to the data key.</summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>A unit appended to values in the tooltip.</summary>
    [Parameter] public string? Unit { get; set; }

    /// <summary>Hides the series; its legend item stays, greyed out.</summary>
    [Parameter] public bool Hide { get; set; }

    /// <summary>The icon in the legend, or <see cref="Blazix.Charts.LegendType.None"/> to leave the series out of it.</summary>
    [Parameter] public LegendType? LegendType { get; set; }

    /// <summary><see cref="Blazix.Charts.LegendType.None"/> leaves the series out of the tooltip.</summary>
    [Parameter] public LegendType? TooltipType { get; set; }

    [Parameter] public string? Fill { get; set; }
    [Parameter] public double? FillOpacity { get; set; }
    [Parameter] public string? Stroke { get; set; }
    [Parameter] public double? StrokeWidth { get; set; }
    [Parameter] public string? StrokeDasharray { get; set; }
    [Parameter] public string? Class { get; set; }

    /// <summary>A stable id for the series. Generated when not set.</summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>Whether the series animates in and between data changes.</summary>
    [Parameter] public AnimationMode IsAnimationActive { get; set; } = AnimationMode.Auto;

    /// <summary>The delay before the animation starts, in milliseconds. Pies wait 400 by default, everything else 0.</summary>
    [Parameter] public double? AnimationBegin { get; set; }

    [Parameter] public double? AnimationDuration { get; set; }
    [Parameter] public AnimationEasing AnimationEasing { get; set; } = AnimationEasing.Ease;

    /// <summary>Shows each data point's value as a label (<c>label</c> in recharts).</summary>
    [Parameter] public bool Label { get; set; }

    /// <summary>Any other SVG attributes, for the series' shapes.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    internal string SeriesId => Id ?? (field ??= $"recharts-{GetType().Name.ToLowerInvariant()}-{Interlocked.Increment(ref _ids)}");
}

/// <summary>A cartesian series: area, bar or line.</summary>
public abstract class CartesianSeries : SeriesBase
{
    [Parameter] public string XAxisId { get; set; } = "0";
    [Parameter] public string YAxisId { get; set; } = "0";
}

/// <summary>An area under (or between) a line (<c>Area</c> in recharts).</summary>
public sealed class Area : CartesianSeries
{
    [Parameter] public CurveType Type { get; set; } = CurveType.Linear;

    /// <summary>Series with the same stack id stack on top of each other.</summary>
    [Parameter] public string? StackId { get; set; }

    [Parameter] public ShapeOptions Dot { get; set; } = ShapeOptions.Hidden;

    /// <summary>Draws each dot yourself.</summary>
    [Parameter] public RenderFragment<DotContext>? DotContent { get; set; }

    /// <summary>The dot on the active point while the tooltip shows.</summary>
    [Parameter] public ShapeOptions ActiveDot { get; set; } = ShapeOptions.Visible;

    [Parameter] public bool ConnectNulls { get; set; }

    /// <summary>Where the area fills down to: a number, or <see cref="AreaBaseValue.DataMin"/> / <see cref="AreaBaseValue.DataMax"/>.</summary>
    [Parameter] public AreaBaseValue? BaseValue { get; set; }
}

/// <summary>Bars (<c>Bar</c> in recharts).</summary>
public sealed class Bar : CartesianSeries
{
    [Parameter] public string? StackId { get; set; }
    [Parameter] public RectRadius Radius { get; set; }
    [Parameter] public Length? BarSize { get; set; }
    [Parameter] public double? MaxBarSize { get; set; }

    /// <summary>The smallest a bar may be, so zero values still show.</summary>
    [Parameter] public double MinPointSize { get; set; }

    /// <summary>A background behind each bar, the height of the plot area.</summary>
    [Parameter] public ShapeOptions Background { get; set; } = ShapeOptions.Hidden;

    /// <summary>How the bar under the tooltip is drawn.</summary>
    [Parameter] public ShapeOptions ActiveBar { get; set; } = ShapeOptions.Hidden;

    /// <summary>Draws each bar yourself, typically with a <see cref="Rectangle"/>.</summary>
    [Parameter] public RenderFragment<BarShapeContext>? Shape { get; set; }
}

/// <summary>A line (<c>Line</c> in recharts).</summary>
public sealed class Line : CartesianSeries
{
    [Parameter] public CurveType Type { get; set; } = CurveType.Linear;
    [Parameter] public ShapeOptions Dot { get; set; } = ShapeOptions.Visible;

    /// <summary>Draws each dot yourself.</summary>
    [Parameter] public RenderFragment<DotContext>? DotContent { get; set; }

    [Parameter] public ShapeOptions ActiveDot { get; set; } = ShapeOptions.Visible;
    [Parameter] public bool ConnectNulls { get; set; }

    /// <summary>Animates points that are new since the last data change in from the right.</summary>
    [Parameter] public bool AnimateNewValues { get; set; } = true;
}

/// <summary>A pie or donut (<c>Pie</c> in recharts). It has its own data.</summary>
/// <typeparam name="TItem">The type of each data point.</typeparam>
public sealed class Pie<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : PieBase
{
    [Parameter] public IEnumerable<TItem>? Data { get; set; }

    internal override ChartData PieData => ChartData.From(Data);
}

/// <summary>The settings of a <see cref="Pie{TItem}"/>.</summary>
public abstract class PieBase : SeriesBase
{
    protected PieBase()
    {
        DataKey = "value";
    }

    /// <summary>The field that names each slice.</summary>
    [Parameter] public string NameKey { get; set; } = "name";

    [Parameter] public Length Cx { get; set; } = "50%";
    [Parameter] public Length Cy { get; set; } = "50%";
    [Parameter] public Length InnerRadius { get; set; } = 0;
    [Parameter] public Length OuterRadius { get; set; } = "80%";
    [Parameter] public double StartAngle { get; set; }
    [Parameter] public double EndAngle { get; set; } = 360;
    [Parameter] public double PaddingAngle { get; set; }
    [Parameter] public double MinAngle { get; set; }
    [Parameter] public Length? CornerRadius { get; set; }

    /// <summary>
    /// Handed to a custom <see cref="Shape"/> as <see cref="SectorShapeContext.MaxRadius"/>; it doesn't limit the slices, as
    /// in recharts. Defaults to half the plot area's diagonal.
    /// </summary>
    [Parameter] public double? MaxRadius { get; set; }

    /// <summary>A line from each slice to its label.</summary>
    [Parameter] public ShapeOptions LabelLine { get; set; } = ShapeOptions.Visible;

    /// <summary>Draws each slice's label yourself.</summary>
    [Parameter] public RenderFragment<PieLabelContext>? LabelContent { get; set; }

    /// <summary>Draws each slice yourself, typically with a <see cref="Sector"/>.</summary>
    [Parameter] public RenderFragment<SectorShapeContext>? Shape { get; set; }

    /// <summary>How the slice under the tooltip is drawn.</summary>
    [Parameter] public ShapeOptions ActiveShape { get; set; } = ShapeOptions.Hidden;

    internal abstract ChartData PieData { get; }
}

/// <summary>A radar's polygon (<c>Radar</c> in recharts).</summary>
public sealed class Radar : SeriesBase
{
    [Parameter] public ShapeOptions Dot { get; set; } = ShapeOptions.Hidden;
    [Parameter] public RenderFragment<DotContext>? DotContent { get; set; }
    [Parameter] public ShapeOptions ActiveDot { get; set; } = ShapeOptions.Visible;
    [Parameter] public bool ConnectNulls { get; set; }
    [Parameter] public string AngleAxisId { get; set; } = "0";
    [Parameter] public string RadiusAxisId { get; set; } = "0";
}

/// <summary>Bars bent around a circle (<c>RadialBar</c> in recharts).</summary>
public sealed class RadialBar : SeriesBase
{
    [Parameter] public ShapeOptions Background { get; set; } = ShapeOptions.Hidden;
    [Parameter] public Length? CornerRadius { get; set; }
    [Parameter] public bool ForceCornerRadius { get; set; }
    [Parameter] public bool CornerIsExternal { get; set; }
    [Parameter] public double MinPointSize { get; set; }
    [Parameter] public string? StackId { get; set; }
    [Parameter] public Length? BarSize { get; set; }
    [Parameter] public double? MaxBarSize { get; set; }
    [Parameter] public RenderFragment<SectorShapeContext>? Shape { get; set; }
    [Parameter] public string AngleAxisId { get; set; } = "0";
    [Parameter] public string RadiusAxisId { get; set; } = "0";
}

/// <summary>Overrides the fill (or other attributes) of one data point's bar, slice or sector, by position.</summary>
public sealed class Cell : ChartChild
{
    [Parameter] public string? Fill { get; set; }
    [Parameter] public string? Stroke { get; set; }
    [Parameter] public string? Class { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
}

/// <summary>A label: on an axis, in the middle of a pie, on a radial axis (<c>Label</c> in recharts).</summary>
public sealed class Label : ChartChild
{
    /// <summary>The text.</summary>
    [Parameter] public object? Value { get; set; }

    [Parameter] public LabelPosition? Position { get; set; }
    [Parameter] public double Offset { get; set; } = 5;
    [Parameter] public double Angle { get; set; }
    [Parameter] public Func<object?, string>? Formatter { get; set; }

    /// <summary>Draws the label yourself; it gets the box (or sector) it labels.</summary>
    [Parameter] public RenderFragment<LabelContext>? Content { get; set; }

    [Parameter] public string? Fill { get; set; }
    [Parameter] public string? Class { get; set; }
    [Parameter] public TextAnchor? TextAnchor { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
}

/// <summary>A label on every data point of a series (<c>LabelList</c> in recharts).</summary>
public sealed class LabelList : ChartChild
{
    /// <summary>The field to show; defaults to the series' value.</summary>
    [Parameter] public string? DataKey { get; set; }

    [Parameter] public LabelPosition? Position { get; set; }
    [Parameter] public double Offset { get; set; } = 5;
    [Parameter] public double Angle { get; set; }
    [Parameter] public Func<object?, string>? Formatter { get; set; }
    [Parameter] public RenderFragment<LabelContext>? Content { get; set; }
    [Parameter] public string? Fill { get; set; }
    [Parameter] public string? Class { get; set; }
    [Parameter] public TextAnchor? TextAnchor { get; set; }
    [Parameter] public bool TextBreakAll { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
}

/// <summary>The tooltip (<c>Tooltip</c> in recharts).</summary>
public class Tooltip : ChartElement
{
    /// <summary>Draws the tooltip's content yourself.</summary>
    [Parameter] public RenderFragment<TooltipContentContext>? Content { get; set; }

    /// <summary>The cursor drawn at the active point: a line, or a band for bar charts.</summary>
    [Parameter] public ShapeOptions Cursor { get; set; } = ShapeOptions.Visible;

    /// <summary>One tooltip for all series at a category (true), or per item (false). By chart when not set.</summary>
    [Parameter] public bool? Shared { get; set; }

    [Parameter] public TooltipTrigger Trigger { get; set; } = TooltipTrigger.Hover;

    /// <summary>The data index the tooltip shows before the pointer moves.</summary>
    [Parameter] public int? DefaultIndex { get; set; }

    /// <summary>Keeps the tooltip shown (true) or hidden (false).</summary>
    [Parameter] public bool? Active { get; set; }

    [Parameter] public double Offset { get; set; } = 10;

    /// <summary>A fixed position, instead of following the pointer.</summary>
    [Parameter] public ChartPoint? Position { get; set; }

    [Parameter] public AxisFlags ReverseDirection { get; set; }
    [Parameter] public AxisFlags AllowEscapeViewBox { get; set; }
    [Parameter] public string Separator { get; set; } = " : ";
    [Parameter] public TooltipFormatter? Formatter { get; set; }
    [Parameter] public Func<object?, IReadOnlyList<TooltipPayloadEntry>, string?>? LabelFormatter { get; set; }

    /// <summary>Orders entries in the default content: by name (the default), or by a key of your own.</summary>
    [Parameter] public Func<TooltipPayloadEntry, object?>? ItemSorter { get; set; }

    [Parameter] public bool FilterNull { get; set; } = true;
    [Parameter] public bool IncludeHidden { get; set; }
    [Parameter] public AnimationMode IsAnimationActive { get; set; } = AnimationMode.Auto;
    [Parameter] public double AnimationDuration { get; set; } = 400;
    [Parameter] public AnimationEasing AnimationEasing { get; set; } = AnimationEasing.Ease;
    [Parameter] public bool UseTranslate3D { get; set; }
    [Parameter] public string? WrapperStyle { get; set; }
    [Parameter] public string? ContentStyle { get; set; }
    [Parameter] public string? LabelStyle { get; set; }
    [Parameter] public string? ItemStyle { get; set; }
    [Parameter] public string? WrapperClass { get; set; }
    [Parameter] public string? LabelClass { get; set; }
    [Parameter] public string AxisId { get; set; } = "0";
}

/// <summary>The legend (<c>Legend</c> in recharts).</summary>
public class Legend : ChartElement
{
    /// <summary>Draws the legend's content yourself.</summary>
    [Parameter] public RenderFragment<LegendContentContext>? Content { get; set; }

    [Parameter] public LegendLayout Layout { get; set; } = LegendLayout.Horizontal;
    [Parameter] public HorizontalAlign Align { get; set; } = HorizontalAlign.Center;
    [Parameter] public VerticalAlign VerticalAlign { get; set; } = VerticalAlign.Bottom;
    [Parameter] public double IconSize { get; set; } = 14;
    [Parameter] public LegendType? IconType { get; set; }
    [Parameter] public string InactiveColor { get; set; } = "#ccc";
    [Parameter] public Func<string?, LegendPayloadEntry, int, string>? Formatter { get; set; }
    [Parameter] public double? Width { get; set; }
    [Parameter] public double? Height { get; set; }

    /// <summary>CSS for the legend's wrapper; <c>top</c>, <c>left</c> and friends replace its computed position.</summary>
    [Parameter] public string? WrapperStyle { get; set; }

    /// <summary>
    /// A class for the custom <see cref="Content"/>: it gets it as <see cref="LegendContentContext.Class"/>, as recharts
    /// hands a <c>Legend</c>'s <c>className</c> to its content element.
    /// </summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Orders items: by value (the default), by data key, or not at all (null).</summary>
    [Parameter] public Func<LegendPayloadEntry, object?>? ItemSorter { get; set; } = static e => e.Value;

    [Parameter] public EventCallback<LegendPayloadEntry> OnClick { get; set; }
    [Parameter] public EventCallback<LegendPayloadEntry> OnMouseEnter { get; set; }
    [Parameter] public EventCallback<LegendPayloadEntry> OnMouseLeave { get; set; }
}
