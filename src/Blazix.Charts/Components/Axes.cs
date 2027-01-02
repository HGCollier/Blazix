using Blazix.Charts.Engine;
using Microsoft.AspNetCore.Components;

namespace Blazix.Charts;

/// <summary>The settings x- and y-axes share (the <c>CartesianAxis</c> props in recharts).</summary>
public abstract class CartesianAxisBase : ChartElementWithChildren
{
    private protected CartesianAxisBase(AxisType type) => Type = type;

    /// <summary>The field of each data point the axis shows. Category axes need it; value axes take it from their series.</summary>
    [Parameter] public string? DataKey { get; set; }

    /// <summary>Reads the axis value from a data point, instead of <see cref="DataKey"/>.</summary>
    [Parameter] public Func<object?, object?>? DataKeySelector { get; set; }

    /// <summary>
    /// Number or category. An <see cref="XAxis"/> is a category axis by default and a <see cref="YAxis"/> a number axis,
    /// whatever the chart's layout. <see cref="AxisType.Auto"/>: category along the chart's layout, number across it.
    /// </summary>
    [Parameter] public AxisType Type { get; set; }

    [Parameter] public ScaleType Scale { get; set; } = ScaleType.Auto;
    [Parameter] public AxisDomain? Domain { get; set; }
    [Parameter] public bool AllowDataOverflow { get; set; }
    [Parameter] public bool AllowDecimals { get; set; } = true;
    [Parameter] public bool AllowDuplicatedCategory { get; set; } = true;
    [Parameter] public bool IncludeHidden { get; set; }

    /// <summary>Hides the axis but keeps its scale.</summary>
    [Parameter] public bool Hide { get; set; }

    /// <summary>Draws the axis inside the plot area instead of beside it.</summary>
    [Parameter] public bool Mirror { get; set; }

    [Parameter] public bool Reversed { get; set; }
    [Parameter] public double Angle { get; set; }
    [Parameter] public AxisInterval Interval { get; set; } = AxisInterval.PreserveEnd;
    [Parameter] public double MinTickGap { get; set; } = 5;
    [Parameter] public int TickCount { get; set; } = 5;
    [Parameter] public NiceTicks NiceTicks { get; set; } = NiceTicks.Auto;

    /// <summary>The tick values to show, instead of computing them.</summary>
    [Parameter] public IReadOnlyList<object?>? Ticks { get; set; }

    /// <summary>Formats a tick value (and its index) as its label.</summary>
    [Parameter] public Func<object?, int, string>? TickFormatter { get; set; }

    /// <summary>Whether to draw tick labels, and their SVG attributes.</summary>
    [Parameter] public ShapeOptions Tick { get; set; } = ShapeOptions.Visible;

    /// <summary>Draws each tick label yourself.</summary>
    [Parameter] public RenderFragment<AxisTickContext>? TickContent { get; set; }

    [Parameter] public ShapeOptions TickLine { get; set; } = ShapeOptions.Visible;
    [Parameter] public ShapeOptions AxisLine { get; set; } = ShapeOptions.Visible;
    [Parameter] public double TickSize { get; set; } = 6;
    [Parameter] public double TickMargin { get; set; } = 2;
    [Parameter] public string Stroke { get; set; } = "#666";
    [Parameter] public string? Unit { get; set; }
    [Parameter] public string? Name { get; set; }

    /// <summary>A label for the axis, as text.</summary>
    [Parameter] public string? Label { get; set; }

    [Parameter] public string? Class { get; set; }

    /// <summary>SVG attributes for the axis' lines and labels (<c>font-size</c>, <c>fill</c>...).</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    internal abstract AxisKind AxisKind { get; }
    internal abstract string AxisIdValue { get; }
}

/// <summary>A chart's x-axis (<c>XAxis</c> in recharts).</summary>
public sealed class XAxis() : CartesianAxisBase(AxisType.Category)
{
    /// <summary>Which x-axis this is, for charts with more than one. Series pick theirs with <c>XAxisId</c>.</summary>
    [Parameter] public string XAxisId { get; set; } = "0";

    [Parameter] public XAxisOrientation Orientation { get; set; } = XAxisOrientation.Bottom;

    /// <summary>The axis' height in pixels.</summary>
    [Parameter] public double Height { get; set; } = 30;

    /// <summary>Space before the first and after the last tick.</summary>
    [Parameter] public AxisPadding Padding { get; set; }

    internal override AxisKind AxisKind => AxisKind.XAxis;
    internal override string AxisIdValue => XAxisId;
}

/// <summary>A chart's y-axis (<c>YAxis</c> in recharts).</summary>
public sealed class YAxis() : CartesianAxisBase(AxisType.Number)
{
    /// <summary>Which y-axis this is, for charts with more than one. Series pick theirs with <c>YAxisId</c>.</summary>
    [Parameter] public string YAxisId { get; set; } = "0";

    [Parameter] public YAxisOrientation Orientation { get; set; } = YAxisOrientation.Left;

    /// <summary>The axis' width in pixels, or <see cref="YAxisWidth.Auto"/> to fit its labels.</summary>
    [Parameter] public YAxisWidth Width { get; set; } = 60;

    /// <summary>Space above the first and below the last tick.</summary>
    [Parameter] public AxisPadding Padding { get; set; }

    internal override AxisKind AxisKind => AxisKind.YAxis;
    internal override string AxisIdValue => YAxisId;

    /// <summary>The width measured in the browser when <see cref="Width"/> is auto.</summary>
    internal double? MeasuredWidth { get; set; }
}

/// <summary>Grid lines behind a cartesian chart (<c>CartesianGrid</c> in recharts).</summary>
public sealed class CartesianGrid : ChartElement
{
    /// <summary>Draws horizontal lines (at the y-axis' ticks).</summary>
    [Parameter] public bool Horizontal { get; set; } = true;

    /// <summary>Draws vertical lines (at the x-axis' ticks).</summary>
    [Parameter] public bool Vertical { get; set; } = true;

    [Parameter] public IReadOnlyList<double>? HorizontalPoints { get; set; }
    [Parameter] public IReadOnlyList<double>? VerticalPoints { get; set; }
    [Parameter] public IReadOnlyList<object?>? HorizontalValues { get; set; }
    [Parameter] public IReadOnlyList<object?>? VerticalValues { get; set; }
    [Parameter] public IReadOnlyList<string>? HorizontalFill { get; set; }
    [Parameter] public IReadOnlyList<string>? VerticalFill { get; set; }
    [Parameter] public bool SyncWithTicks { get; set; }
    [Parameter] public string Stroke { get; set; } = "#ccc";
    [Parameter] public string Fill { get; set; } = "none";
    [Parameter] public double? FillOpacity { get; set; }
    [Parameter] public string? StrokeDasharray { get; set; }
    [Parameter] public string XAxisId { get; set; } = "0";
    [Parameter] public string YAxisId { get; set; } = "0";
    [Parameter] public double? X { get; set; }
    [Parameter] public double? Y { get; set; }
    [Parameter] public double? Width { get; set; }
    [Parameter] public double? Height { get; set; }
    [Parameter] public string? Class { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
}

/// <summary>The grid of a polar chart: rings and spokes (<c>PolarGrid</c> in recharts).</summary>
public sealed class PolarGrid : ChartElement
{
    [Parameter] public PolarGridType GridType { get; set; } = PolarGridType.Polygon;

    /// <summary>Draws the spokes from the center to each angle.</summary>
    [Parameter] public bool RadialLines { get; set; } = true;

    /// <summary>The angles of the spokes, instead of the angle axis' ticks.</summary>
    [Parameter] public IReadOnlyList<double>? PolarAngles { get; set; }

    /// <summary>The radii of the rings, instead of the radius axis' ticks.</summary>
    [Parameter] public IReadOnlyList<double>? PolarRadius { get; set; }

    [Parameter] public string? Stroke { get; set; }
    [Parameter] public string? Fill { get; set; }
    [Parameter] public double? FillOpacity { get; set; }
    [Parameter] public string? StrokeDasharray { get; set; }
    [Parameter] public string AngleAxisId { get; set; } = "0";
    [Parameter] public string RadiusAxisId { get; set; } = "0";
    [Parameter] public string? Class { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
}

/// <summary>Settings polar axes share.</summary>
public abstract class PolarAxisBase : ChartElementWithChildren
{
    [Parameter] public string? DataKey { get; set; }
    [Parameter] public Func<object?, object?>? DataKeySelector { get; set; }
    [Parameter] public AxisType Type { get; set; } = AxisType.Auto;
    [Parameter] public ScaleType Scale { get; set; } = ScaleType.Auto;
    [Parameter] public AxisDomain? Domain { get; set; }
    [Parameter] public bool AllowDecimals { get; set; }
    [Parameter] public bool Reversed { get; set; }
    [Parameter] public bool Hide { get; set; }
    [Parameter] public int? TickCount { get; set; }
    [Parameter] public IReadOnlyList<object?>? Ticks { get; set; }
    [Parameter] public NiceTicks NiceTicks { get; set; } = NiceTicks.Auto;
    [Parameter] public Func<object?, int, string>? TickFormatter { get; set; }
    [Parameter] public ShapeOptions Tick { get; set; } = ShapeOptions.Visible;
    [Parameter] public RenderFragment<AxisTickContext>? TickContent { get; set; }
    [Parameter] public ShapeOptions TickLine { get; set; } = ShapeOptions.Visible;
    [Parameter] public ShapeOptions AxisLine { get; set; } = ShapeOptions.Visible;
    [Parameter] public string? Stroke { get; set; }
    [Parameter] public string? Name { get; set; }
    [Parameter] public string? Class { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
}

/// <summary>The axis around a polar chart (<c>PolarAngleAxis</c> in recharts).</summary>
public sealed class PolarAngleAxis : PolarAxisBase
{
    [Parameter] public string AngleAxisId { get; set; } = "0";

    /// <summary>The shape of the axis line.</summary>
    [Parameter] public PolarGridType AxisLineType { get; set; } = PolarGridType.Polygon;

    [Parameter] public AngleAxisOrientation Orientation { get; set; } = AngleAxisOrientation.Outer;
    [Parameter] public double TickSize { get; set; } = 8;
}

/// <summary>The axis out from the center of a polar chart (<c>PolarRadiusAxis</c> in recharts).</summary>
public sealed class PolarRadiusAxis : PolarAxisBase
{
    public PolarRadiusAxis()
    {
        Stroke = "#ccc";
        TickCount = 5;
    }

    [Parameter] public string RadiusAxisId { get; set; } = "0";

    /// <summary>The angle the axis is drawn at.</summary>
    [Parameter] public double Angle { get; set; }

    [Parameter] public RadiusAxisOrientation Orientation { get; set; } = RadiusAxisOrientation.Right;
    [Parameter] public bool AllowDuplicatedCategory { get; set; } = true;
    [Parameter] public bool AllowDataOverflow { get; set; }
    [Parameter] public bool IncludeHidden { get; set; }
}
