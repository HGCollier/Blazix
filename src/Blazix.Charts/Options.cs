using Blazix.Charts.Core;

namespace Blazix.Charts;

/// <summary>
/// Shows or hides a part of a chart (a dot, a bar's background, the tooltip cursor, an axis line) and styles it.
/// <c>false</c> hides it and <c>true</c> shows it with its defaults, as in recharts; an object sets its SVG attributes,
/// like <c>dot={{ r: 6 }}</c> in recharts.
/// </summary>
public sealed class ShapeOptions
{
    /// <summary>Whether the part is drawn.</summary>
    public bool Show { get; init; } = true;

    /// <summary>The radius, for dots.</summary>
    public double? R { get; init; }

    public string? Fill { get; init; }
    public double? FillOpacity { get; init; }
    public string? Stroke { get; init; }
    public double? StrokeWidth { get; init; }
    public double? StrokeOpacity { get; init; }
    public string? StrokeDasharray { get; init; }

    /// <summary>The corner radius, for rectangles.</summary>
    public double? Radius { get; init; }

    /// <summary>A CSS class added to the part.</summary>
    public string? Class { get; init; }

    /// <summary>Any other SVG attributes.</summary>
    public IReadOnlyDictionary<string, object>? Attributes { get; init; }

    /// <summary>Shown with its defaults.</summary>
    public static ShapeOptions Visible { get; } = new();

    /// <summary>Not drawn.</summary>
    public static ShapeOptions Hidden { get; } = new() { Show = false };

    public static implicit operator ShapeOptions(bool show) => show ? Visible : Hidden;

    /// <summary>The attributes this sets, for merging over a part's defaults.</summary>
    internal void WriteTo(SvgAttributes attrs)
    {
        attrs.Set("r", R);
        attrs.Set("fill", Fill);
        attrs.Set("fill-opacity", FillOpacity);
        attrs.Set("stroke", Stroke);
        attrs.Set("stroke-width", StrokeWidth);
        attrs.Set("stroke-opacity", StrokeOpacity);
        attrs.Set("stroke-dasharray", StrokeDasharray);
        attrs.Merge(Attributes);
    }

    internal bool HasCustomProps => R is not null || Fill is not null || FillOpacity is not null || Stroke is not null
        || StrokeWidth is not null || StrokeOpacity is not null || StrokeDasharray is not null || Radius is not null
        || Class is not null || Attributes is { Count: > 0 };
}

/// <summary>A bar's corner radius: one for every corner, or top-left, top-right, bottom-right, bottom-left.</summary>
public readonly record struct RectRadius
{
    internal double All { get; init; }
    internal double[]? Corners { get; init; }

    public static implicit operator RectRadius(double all) => new() { All = all };
    public static implicit operator RectRadius(int all) => new() { All = all };
    public static implicit operator RectRadius(double[] corners) => new() { Corners = corners };
    public static implicit operator RectRadius(int[] corners) => new() { Corners = [.. corners.Select(c => (double)c)] };

    /// <summary>Equal radii are equal, whichever arrays hold them.</summary>
    public bool Equals(RectRadius other) =>
        All == other.All && (Corners ?? []).AsSpan().SequenceEqual(other.Corners ?? []) && Corners is null == other.Corners is null;

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(All, Corners?.Length);
}

/// <summary>The width of a y-axis: pixels, or <see cref="Auto"/> to fit its tick labels.</summary>
public readonly record struct YAxisWidth
{
    internal double? Pixels { get; init; }
    internal bool IsAuto => Pixels is null;

    /// <summary>Fits the widest tick label (and the axis label), measured in the browser.</summary>
    public static YAxisWidth Auto { get; } = new();

    public static implicit operator YAxisWidth(double pixels) => new() { Pixels = pixels };
    public static implicit operator YAxisWidth(int pixels) => new() { Pixels = pixels };
}

/// <summary>A width and height in pixels.</summary>
public readonly record struct ChartSize(double Width, double Height);

/// <summary>Whether an axis value sits clear of the tooltip in either direction.</summary>
public readonly record struct AxisFlags(bool X, bool Y);

/// <summary>Formats a tooltip value: returns the value's text, or null to leave the entry out.</summary>
public delegate string? TooltipFormatter(object? value, string? name, TooltipPayloadEntry entry, int index);

/// <summary>One series' entry in the tooltip: what recharts calls a payload item.</summary>
public sealed class TooltipPayloadEntry
{
    /// <summary>The series' name: its <c>Name</c>, else its data key, or for a pie the sector's name.</summary>
    public string? Name { get; init; }

    /// <summary>The value at the active point.</summary>
    public object? Value { get; init; }

    /// <summary>The data key the value was read with.</summary>
    public string? DataKey { get; init; }

    /// <summary>The data point (row) the value came from.</summary>
    public object? Payload { get; init; }

    /// <summary>The series' color: its stroke, else its fill.</summary>
    public string? Color { get; init; }

    public string? Fill { get; init; }
    public string? Stroke { get; init; }
    public double? StrokeWidth { get; init; }
    public string? Unit { get; init; }

    /// <summary>The legend icon type, or <see cref="LegendType.None"/> to hide the entry.</summary>
    public LegendType? Type { get; init; }

    /// <summary>Whether the series is hidden.</summary>
    public bool Hide { get; init; }

    /// <summary>The id of the graphical item (series) the entry belongs to.</summary>
    public string? GraphicalItemId { get; init; }

    /// <summary>Reads another field of the data point, as <c>payload[key]</c> in recharts does.</summary>
    public object? GetPayloadValue(string key) => Payload is null ? null : PayloadAccessor?.Get(Payload, key);

    internal DataAccessor? PayloadAccessor { get; init; }
}

/// <summary>One item in the legend.</summary>
public sealed class LegendPayloadEntry
{
    /// <summary>The text: the series' name, else its data key.</summary>
    public string? Value { get; init; }

    public string? Color { get; init; }
    public LegendType Type { get; init; }

    /// <summary>The series' data key.</summary>
    public string? DataKey { get; init; }

    /// <summary>Whether the series is hidden (drawn in the inactive color).</summary>
    public bool Inactive { get; init; }

    /// <summary>For a pie, the data point the slice shows.</summary>
    public object? Payload { get; init; }

    /// <summary>The series' stroke-dasharray, for <see cref="LegendType.PlainLine"/> icons.</summary>
    public string? StrokeDasharray { get; init; }

    internal DataAccessor? PayloadAccessor { get; init; }

    /// <summary>Reads a field of <see cref="Payload"/>.</summary>
    public object? GetPayloadValue(string key) => Payload is null ? null : PayloadAccessor?.Get(Payload, key);
}

/// <summary>What a custom tooltip <c>Content</c> receives: <c>TooltipContentProps</c> in recharts.</summary>
public sealed class TooltipContentContext
{
    /// <summary>Whether the tooltip is showing.</summary>
    public bool Active { get; init; }

    /// <summary>The entries for the active point, one per series.</summary>
    public IReadOnlyList<TooltipPayloadEntry> Payload { get; init; } = [];

    /// <summary>The active category (the tooltip axis' value), for axis tooltips.</summary>
    public object? Label { get; init; }

    /// <summary>The index of the active data point (<c>activeIndex</c> in recharts).</summary>
    public int? ActiveIndex { get; init; }

    /// <summary>Where the tooltip points, in chart pixels.</summary>
    public ChartPoint? Coordinate { get; init; }

    public string Separator { get; init; } = " : ";
    public TooltipFormatter? Formatter { get; init; }
    public Func<object?, IReadOnlyList<TooltipPayloadEntry>, string?>? LabelFormatter { get; init; }
    public bool AccessibilityLayer { get; init; }
}

/// <summary>What a custom legend <c>Content</c> receives.</summary>
public sealed class LegendContentContext
{
    public IReadOnlyList<LegendPayloadEntry> Payload { get; init; } = [];
    public LegendLayout Layout { get; init; }
    public HorizontalAlign Align { get; init; }
    public VerticalAlign VerticalAlign { get; init; }
    public double IconSize { get; init; }

    /// <summary>The legend's <see cref="Legend.Class"/>, for the content to put on its root.</summary>
    public string? Class { get; init; }
}

/// <summary>The box a label is placed in: a cartesian rectangle, or a polar sector.</summary>
public sealed class LabelViewBox
{
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }

    /// <summary>Whether this is a polar view box (<see cref="Cx"/> etc. are set).</summary>
    public bool IsPolar { get; init; }

    public double Cx { get; init; }
    public double Cy { get; init; }
    public double InnerRadius { get; init; }
    public double OuterRadius { get; init; }
    public double StartAngle { get; init; }
    public double EndAngle { get; init; }
}

/// <summary>What a custom label <c>Content</c> receives.</summary>
public sealed class LabelContext
{
    public LabelViewBox ViewBox { get; init; } = new();

    /// <summary>The label's value (the data value, for a label list).</summary>
    public object? Value { get; init; }

    /// <summary>For a label list, the index of the data point.</summary>
    public int Index { get; init; }

    /// <summary>For a label list, the data point.</summary>
    public object? Payload { get; init; }

    public double Offset { get; init; }
    public LabelPosition Position { get; init; }

    /// <summary>Where the default label would draw its text, and how it would anchor it.</summary>
    public double X { get; init; }

    public double Y { get; init; }
    public TextAnchor TextAnchor { get; init; }
    public VerticalAnchor VerticalAnchor { get; init; }

    public string? Fill { get; init; }

    internal DataAccessor? PayloadAccessor { get; init; }

    /// <summary>Reads a field of <see cref="Payload"/>.</summary>
    public object? GetPayloadValue(string key) => Payload is null ? null : PayloadAccessor?.Get(Payload, key);
}

/// <summary>What a custom dot receives (<c>DotProps</c> in recharts).</summary>
public sealed class DotContext
{
    public double Cx { get; init; }
    public double Cy { get; init; }
    public double R { get; init; }
    public int Index { get; init; }
    public object? Value { get; init; }
    public object? Payload { get; init; }
    public string? DataKey { get; init; }
    public string? Fill { get; init; }
    public string? Stroke { get; init; }
    public double? StrokeWidth { get; init; }

    internal DataAccessor? PayloadAccessor { get; init; }

    /// <summary>Reads a field of <see cref="Payload"/>.</summary>
    public object? GetPayloadValue(string key) => Payload is null ? null : PayloadAccessor?.Get(Payload, key);
}

/// <summary>What a custom bar shape receives (<c>BarShapeProps</c> in recharts). Draw it with <see cref="Rectangle"/>.</summary>
public sealed class BarShapeContext
{
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public int Index { get; init; }
    public object? Value { get; init; }
    public object? Payload { get; init; }
    public string? DataKey { get; init; }
    public string? Fill { get; init; }
    public string? Stroke { get; init; }
    public double? StrokeWidth { get; init; }
    public RectRadius Radius { get; init; }

    /// <summary>Whether the bar is the active (hovered) one.</summary>
    public bool IsActive { get; init; }

    /// <summary>The bar's other SVG attributes.</summary>
    public IReadOnlyDictionary<string, object>? Attributes { get; init; }

    internal DataAccessor? PayloadAccessor { get; init; }

    /// <summary>Reads a field of <see cref="Payload"/>.</summary>
    public object? GetPayloadValue(string key) => Payload is null ? null : PayloadAccessor?.Get(Payload, key);
}

/// <summary>What a custom pie or radial bar sector receives. Draw it with <see cref="Sector"/>.</summary>
public sealed class SectorShapeContext
{
    public double Cx { get; init; }
    public double Cy { get; init; }
    public double InnerRadius { get; init; }
    public double OuterRadius { get; init; }
    public double StartAngle { get; init; }
    public double EndAngle { get; init; }
    public double MidAngle { get; init; }
    public double Percent { get; init; }
    public int Index { get; init; }
    public object? Value { get; init; }
    public string? Name { get; init; }
    public object? Payload { get; init; }
    public string? Fill { get; init; }
    public string? Stroke { get; init; }
    public double? StrokeWidth { get; init; }
    public object? CornerRadius { get; init; }

    /// <summary>For pies: <see cref="PieBase.MaxRadius"/>, or half the plot area's diagonal.</summary>
    public double? MaxRadius { get; init; }

    public bool IsActive { get; init; }

    /// <summary>The sector's other SVG attributes.</summary>
    public IReadOnlyDictionary<string, object>? Attributes { get; init; }

    internal DataAccessor? PayloadAccessor { get; init; }

    /// <summary>Reads a field of <see cref="Payload"/>.</summary>
    public object? GetPayloadValue(string key) => Payload is null ? null : PayloadAccessor?.Get(Payload, key);
}

/// <summary>What a custom pie label receives (<c>PieLabelRenderProps</c> in recharts).</summary>
public sealed class PieLabelContext
{
    /// <summary>Where the label goes: past the slice's outer edge.</summary>
    public double X { get; init; }

    public double Y { get; init; }
    public double Cx { get; init; }
    public double Cy { get; init; }
    public double InnerRadius { get; init; }
    public double OuterRadius { get; init; }
    public double MidAngle { get; init; }
    public double Percent { get; init; }
    public TextAnchor TextAnchor { get; init; }
    public int Index { get; init; }
    public object? Value { get; init; }
    public string? Name { get; init; }
    public object? Payload { get; init; }
    public string? Fill { get; init; }

    internal DataAccessor? PayloadAccessor { get; init; }

    /// <summary>Reads a field of <see cref="Payload"/>.</summary>
    public object? GetPayloadValue(string key) => Payload is null ? null : PayloadAccessor?.Get(Payload, key);
}

/// <summary>What a custom axis tick receives.</summary>
public sealed class AxisTickContext
{
    public double X { get; init; }
    public double Y { get; init; }
    public int Index { get; init; }

    /// <summary>The tick's value.</summary>
    public object? Value { get; init; }

    /// <summary>The tick's text, after the tick formatter.</summary>
    public string Text { get; init; } = "";

    /// <summary>The tick's position along the axis.</summary>
    public double Coordinate { get; init; }

    public TextAnchor TextAnchor { get; init; }
    public VerticalAnchor VerticalAnchor { get; init; }
    public string? Fill { get; init; }
    public int VisibleTicksCount { get; init; }
}
