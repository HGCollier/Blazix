using System.Globalization;
using Blazix.Charts.Core;
using Blazix.Charts.Engine;

namespace Blazix.Charts;

/// <summary>How a chart lays out: cartesian charts run horizontal or vertical, polar charts centric or radial.</summary>
public enum ChartLayout
{
    /// <summary>The category axis is horizontal (x), values go up.</summary>
    Horizontal,

    /// <summary>The category axis is vertical (y), values go across.</summary>
    Vertical,

    /// <summary>Categories go around the circle (radar charts).</summary>
    Centric,

    /// <summary>Categories go out from the center (radial bar charts).</summary>
    Radial,
}

/// <summary>How a line or area joins its points: d3-shape's curves.</summary>
public enum CurveType
{
    Linear,
    LinearClosed,
    Basis,
    BasisClosed,
    BasisOpen,

    /// <summary><see cref="BumpX"/> or <see cref="BumpY"/>, by the chart's layout.</summary>
    Bump,
    BumpX,
    BumpY,
    Natural,

    /// <summary><see cref="MonotoneX"/> or <see cref="MonotoneY"/>, by the chart's layout.</summary>
    Monotone,
    MonotoneX,
    MonotoneY,
    Step,
    StepBefore,
    StepAfter,
}

/// <summary>
/// Whether an axis shows numbers or categories. <see cref="Auto"/> picks by the chart's layout: category along it, number
/// across it.
/// </summary>
public enum AxisType
{
    Auto,
    Number,
    Category,
}

/// <summary>The scale an axis maps values with. <see cref="Auto"/> picks the one recharts picks.</summary>
public enum ScaleType
{
    Auto,
    Linear,
    Band,
    Point,
}

/// <summary>Where an x-axis sits.</summary>
public enum XAxisOrientation
{
    Bottom,
    Top,
}

/// <summary>Where a y-axis sits.</summary>
public enum YAxisOrientation
{
    Left,
    Right,
}

/// <summary>How a numeric axis picks round tick values.</summary>
public enum NiceTicks
{
    /// <summary>Round ticks for linear scales whose domain is computed from the data.</summary>
    Auto,

    /// <summary>No rounding: ticks come straight from the domain.</summary>
    None,
    Adaptive,

    /// <summary>Steps of 1, 2, 2.5 or 5 times a power of ten.</summary>
    Snap125,
}

/// <summary>How stacked series offset from each other: d3-shape's stack offsets, and the sign and positive offsets recharts adds.</summary>
public enum StackOffset
{
    None,

    /// <summary>Normalizes each stack to 0–1 (percentages).</summary>
    Expand,
    Silhouette,
    Wiggle,

    /// <summary>Positive values stack up from zero and negative ones down.</summary>
    Sign,

    /// <summary>Only positive values stack; negative ones are dropped.</summary>
    Positive,
}

/// <summary>The icon a legend item, or a tooltip entry, draws for a series.</summary>
public enum LegendType
{
    Line,
    PlainLine,
    Square,
    Rect,
    Circle,
    Cross,
    Diamond,
    Star,
    Triangle,
    Wye,

    /// <summary>Hides the series from the legend and tooltip.</summary>
    None,
}

/// <summary>How the legend lays out its items.</summary>
public enum LegendLayout
{
    Horizontal,
    Vertical,
}

/// <summary>Horizontal alignment of the legend.</summary>
public enum HorizontalAlign
{
    Left,
    Center,
    Right,
}

/// <summary>Vertical alignment of the legend.</summary>
public enum VerticalAlign
{
    Top,
    Middle,
    Bottom,
}

/// <summary>What shows the tooltip.</summary>
public enum TooltipTrigger
{
    Hover,
    Click,
}

/// <summary>Where a label sits relative to the shape it labels.</summary>
public enum LabelPosition
{
    Middle,
    Top,
    Left,
    Right,
    Bottom,
    Inside,
    Outside,
    InsideLeft,
    InsideRight,
    InsideTop,
    InsideBottom,
    InsideTopLeft,
    InsideBottomLeft,
    InsideTopRight,
    InsideBottomRight,
    InsideStart,
    InsideEnd,
    End,
    Center,
    CenterTop,
    CenterBottom,
}

/// <summary>SVG <c>text-anchor</c>.</summary>
public enum TextAnchor
{
    Start,
    Middle,
    End,
    Inherit,
}

/// <summary>Which edge of a text block lines up with its y coordinate.</summary>
public enum VerticalAnchor
{
    Start,
    Middle,
    End,
}

/// <summary>The shape of a polar grid's rings.</summary>
public enum PolarGridType
{
    Polygon,
    Circle,
}

/// <summary>Which side of the outer ring a polar angle axis draws its ticks on.</summary>
public enum AngleAxisOrientation
{
    Outer,
    Inner,
}

/// <summary>Where a polar radius axis puts its tick labels.</summary>
public enum RadiusAxisOrientation
{
    Right,
    Left,
    Middle,
}

/// <summary>The easing of a chart's animations.</summary>
public enum AnimationEasing
{
    Ease,
    EaseIn,
    EaseOut,
    EaseInOut,
    Linear,
    Spring,
}

/// <summary>Whether a chart animates: <see cref="Auto"/> does unless the user prefers reduced motion.</summary>
public enum AnimationMode
{
    Auto,
    On,
    Off,
}

/// <summary>The style a tooltip indicator or legend uses for a series.</summary>
public enum TooltipIndicator
{
    Dot,
    Line,
    Dashed,
}

/// <summary>The space around a chart's plot area, in pixels.</summary>
public readonly record struct Margin(double Top, double Right, double Bottom, double Left)
{
    /// <summary>The default in recharts: 5 on every side.</summary>
    public static readonly Margin Default = new(5, 5, 5, 5);

    /// <summary>The same margin on every side.</summary>
    public static implicit operator Margin(double all) => new(all, all, all, all);

    /// <summary>The same margin on every side.</summary>
    public static implicit operator Margin(int all) => new(all, all, all, all);
}

/// <summary>A point in the chart, in pixels.</summary>
public readonly record struct ChartPoint(double X, double Y);

/// <summary>
/// Which ticks an axis keeps when they don't all fit: a number n shows every (n + 1)th tick, the named strategies drop
/// ticks whose labels would overlap (<c>interval</c> in recharts).
/// </summary>
public readonly record struct AxisInterval
{
    private AxisInterval(int? every, AxisIntervalMode mode)
    {
        Every = every;
        Mode = mode;
    }

    internal int? Every { get; }
    internal AxisIntervalMode Mode { get; }

    /// <summary>Keeps the last tick, and drops ones that overlap before it. The default.</summary>
    public static AxisInterval PreserveEnd { get; } = new(null, AxisIntervalMode.PreserveEnd);

    /// <summary>Keeps the first tick, and drops ones that overlap after it.</summary>
    public static AxisInterval PreserveStart { get; } = new(null, AxisIntervalMode.PreserveStart);

    /// <summary>Keeps the first and last ticks.</summary>
    public static AxisInterval PreserveStartEnd { get; } = new(null, AxisIntervalMode.PreserveStartEnd);

    /// <summary>Evenly spaced ticks, starting from the first.</summary>
    public static AxisInterval EquidistantPreserveStart { get; } = new(null, AxisIntervalMode.EquidistantPreserveStart);

    /// <summary>Evenly spaced ticks, ending on the last.</summary>
    public static AxisInterval EquidistantPreserveEnd { get; } = new(null, AxisIntervalMode.EquidistantPreserveEnd);

    /// <summary>Every (n + 1)th tick: 0 shows them all.</summary>
    public static AxisInterval Skip(int n) => new(n, AxisIntervalMode.Skip);

    /// <summary>Every (n + 1)th tick: 0 shows them all.</summary>
    public static implicit operator AxisInterval(int n) => Skip(n);
}

/// <summary>One end of an axis domain: a number, <c>auto</c>, the data's min or max, optionally padded, or a function of it.</summary>
public sealed class DomainBound
{
    private DomainBound()
    {
    }

    internal double? Value { get; private init; }
    internal DomainKeyword? Keyword { get; private init; }
    internal double Padding { get; private init; }
    internal Func<double, double>? Function { get; private init; }

    /// <summary>The data's extent, rounded by nice ticks.</summary>
    public static DomainBound Auto { get; } = new() { Keyword = DomainKeyword.Auto };

    /// <summary>The smallest data value.</summary>
    public static DomainBound DataMin { get; } = new() { Keyword = DomainKeyword.DataMin };

    /// <summary>The largest data value.</summary>
    public static DomainBound DataMax { get; } = new() { Keyword = DomainKeyword.DataMax };

    /// <summary>The smallest data value minus <paramref name="padding"/> (<c>dataMin - 10</c>).</summary>
    public static DomainBound DataMinMinus(double padding) => new() { Keyword = DomainKeyword.DataMinMinus, Padding = padding };

    /// <summary>The largest data value plus <paramref name="padding"/> (<c>dataMax + 10</c>).</summary>
    public static DomainBound DataMaxPlus(double padding) => new() { Keyword = DomainKeyword.DataMaxPlus, Padding = padding };

    /// <summary>A fixed number.</summary>
    public static implicit operator DomainBound(double value) => new() { Value = value };

    /// <summary>A fixed number.</summary>
    public static implicit operator DomainBound(int value) => new() { Value = value };

    /// <summary>A function of the data's min (for the lower bound) or max (for the upper).</summary>
    public static implicit operator DomainBound(Func<double, double> function) => new() { Function = function };

    /// <summary>The string forms recharts takes: <c>auto</c>, <c>dataMin</c>, <c>dataMax</c>, <c>dataMin - 5</c>, <c>dataMax + 5</c>.</summary>
    public static implicit operator DomainBound(string value) => Parse(value);

    /// <summary>Parses the string forms recharts takes, or a number.</summary>
    public static DomainBound Parse(string value)
    {
        var compact = value.Replace(" ", "", StringComparison.Ordinal);
        switch (compact)
        {
            case "auto":
                return Auto;
            case "dataMin":
                return DataMin;
            case "dataMax":
                return DataMax;
        }
        if (compact.StartsWith("dataMin-", StringComparison.Ordinal)
            && double.TryParse(compact[8..], NumberStyles.Float, CultureInfo.InvariantCulture, out var minus))
        {
            return DataMinMinus(minus);
        }
        if (compact.StartsWith("dataMax+", StringComparison.Ordinal)
            && double.TryParse(compact[8..], NumberStyles.Float, CultureInfo.InvariantCulture, out var plus))
        {
            return DataMaxPlus(plus);
        }
        if (double.TryParse(compact, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return number;
        }
        return new DomainBound { Keyword = DomainKeyword.Unrecognized };
    }
}

/// <summary>
/// An axis's domain: a numeric range whose ends are <see cref="DomainBound"/>s, a list of categories, or a function of
/// the data's extent (<c>domain</c> in recharts).
/// </summary>
public sealed class AxisDomain
{
    private AxisDomain()
    {
    }

    internal DomainBound? Min { get; private init; }
    internal DomainBound? Max { get; private init; }
    internal IReadOnlyList<object?>? Categories { get; private init; }
    internal Func<(double Min, double Max), bool, (double Min, double Max)>? Function { get; private init; }

    /// <summary>A numeric domain, e.g. <c>AxisDomain.Range(0, "dataMax + 10")</c>.</summary>
    public static AxisDomain Range(DomainBound min, DomainBound max) => new() { Min = min, Max = max };

    /// <summary>A list of categories. Like recharts, a category axis shows its data's categories, in the data's order, whatever these are.</summary>
    public static AxisDomain Of(params object?[] categories) => new() { Categories = categories };

    /// <summary>A domain computed from the data's extent and whether the axis allows data overflow.</summary>
    public static AxisDomain From(Func<(double Min, double Max), bool, (double Min, double Max)> function) =>
        new() { Function = function };
}

/// <summary>Padding at the ends of an axis: pixels, or <c>gap</c> / <c>no-gap</c> computed from the data.</summary>
public readonly record struct AxisPadding
{
    internal double Start { get; init; }
    internal double End { get; init; }
    internal AxisPaddingKeyword? Keyword { get; init; }

    /// <summary>Pixels at the start (left or top) and end (right or bottom).</summary>
    public AxisPadding(double start, double end)
    {
        Start = start;
        End = end;
    }

    /// <summary>Half the smallest gap between data points at each end.</summary>
    public static AxisPadding Gap { get; } = new() { Keyword = AxisPaddingKeyword.Gap };

    /// <summary>Padding that removes the gap a bar category leaves.</summary>
    public static AxisPadding NoGap { get; } = new() { Keyword = AxisPaddingKeyword.NoGap };

    /// <summary>The same padding at both ends.</summary>
    public static implicit operator AxisPadding(double both) => new(both, both);

    /// <summary>The same padding at both ends.</summary>
    public static implicit operator AxisPadding(int both) => new(both, both);
}

/// <summary>
/// Where an area fills down to: a number, or the low or high end of its value axis (<c>baseValue</c> in recharts).
/// Leave it unset for what recharts does by default: zero, or the end of the axis nearest zero.
/// </summary>
public readonly record struct AreaBaseValue
{
    internal double? Value { get; private init; }
    internal AreaBaseKeyword? Keyword { get; private init; }

    /// <summary>The low end of the value axis (<c>"dataMin"</c> in recharts).</summary>
    public static AreaBaseValue DataMin { get; } = new() { Keyword = AreaBaseKeyword.DataMin };

    /// <summary>The high end of the value axis (<c>"dataMax"</c> in recharts).</summary>
    public static AreaBaseValue DataMax { get; } = new() { Keyword = AreaBaseKeyword.DataMax };

    /// <summary>A fixed value.</summary>
    public static implicit operator AreaBaseValue(double value) => new() { Value = value };

    /// <summary>A fixed value.</summary>
    public static implicit operator AreaBaseValue(int value) => new() { Value = value };
}

/// <summary>A size or position given in pixels or as a percentage, like <c>number | `${number}%`</c> in recharts.</summary>
public readonly record struct Length
{
    internal object Raw { get; }

    private Length(object raw) => Raw = raw;

    /// <summary>Resolves against <paramref name="total"/>, as <c>getPercentValue</c> in recharts does.</summary>
    internal double Resolve(double total, double fallback = 0, bool validate = false) =>
        JsNumber.GetPercentValue(Raw, total, fallback, validate);

    /// <summary>Whether this is a percentage.</summary>
    internal bool IsPercent => Raw is string s && s.EndsWith('%');

    /// <summary>Pixels.</summary>
    public static implicit operator Length(double pixels) => new(pixels);

    /// <summary>Pixels.</summary>
    public static implicit operator Length(int pixels) => new((double)pixels);

    /// <summary>A percentage such as <c>"80%"</c>, or a number as a string.</summary>
    public static implicit operator Length(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Raw is double d ? JsNumber.Format(d) : Raw.ToString() ?? "";
}
