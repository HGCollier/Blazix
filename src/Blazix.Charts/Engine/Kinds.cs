namespace Blazix.Charts.Engine;

/// <summary>Which kind of chart a <see cref="ChartBase"/> is (recharts' chart names).</summary>
internal enum ChartKind
{
    Area,
    Bar,
    Line,
    Composed,
    Pie,
    Radar,
    RadialBar,
}

/// <summary>Which axis an <see cref="AxisSettings"/> is: the cartesian x and y, or the polar angle and radius.</summary>
internal enum AxisKind
{
    XAxis,
    YAxis,
    AngleAxis,
    RadiusAxis,
}

/// <summary>Which edge of the plot area a cartesian axis sits on.</summary>
internal enum AxisSide
{
    Top,
    Bottom,
    Left,
    Right,
}

/// <summary>The kind of a graphical item: a series of the chart.</summary>
internal enum SeriesKind
{
    Area,
    Bar,
    Line,
    Radar,
    RadialBar,
    Pie,
}

/// <summary>The named strategies of an <see cref="AxisInterval"/>, or <see cref="Skip"/> for every (n + 1)th tick.</summary>
internal enum AxisIntervalMode
{
    PreserveEnd,
    PreserveStart,
    PreserveStartEnd,
    EquidistantPreserveStart,
    EquidistantPreserveEnd,
    Skip,
}

/// <summary>The keyword forms of a <see cref="DomainBound"/>.</summary>
internal enum DomainKeyword
{
    Auto,
    DataMin,
    DataMax,
    DataMinMinus,
    DataMaxPlus,

    /// <summary>A string <see cref="DomainBound.Parse"/> didn't recognize: resolves to the data's edge, as recharts does.</summary>
    Unrecognized,
}

/// <summary>The keyword forms of an <see cref="AxisPadding"/>.</summary>
internal enum AxisPaddingKeyword
{
    Gap,
    NoGap,
}

/// <summary>The keyword forms of an <see cref="AreaBaseValue"/>.</summary>
internal enum AreaBaseKeyword
{
    DataMin,
    DataMax,
}

internal static class KindNames
{
    /// <summary>recharts' name for the axis, as it appears in class names and the browser script.</summary>
    public static string Name(this AxisKind kind) => kind switch
    {
        AxisKind.XAxis => "xAxis",
        AxisKind.YAxis => "yAxis",
        AxisKind.AngleAxis => "angleAxis",
        _ => "radiusAxis",
    };

    public static bool IsCartesian(this AxisKind kind) => kind is AxisKind.XAxis or AxisKind.YAxis;

    /// <summary>Whether ticks along this side are laid out across the width (the x axes).</summary>
    public static bool IsHorizontal(this AxisSide side) => side is AxisSide.Top or AxisSide.Bottom;
}
