using Blazix.Charts.Core;

namespace Blazix.Charts.Engine;

/// <summary>The space the axes, legend and margin take around the plot area (recharts' <c>ChartOffsetInternal</c>).</summary>
internal sealed record Offset(double Top, double Right, double Bottom, double Left, double Width, double Height, double BrushBottom);

/// <summary>A tick: a value and where it sits on its axis.</summary>
internal sealed record TickItem(double Coordinate, object? Value, int Index, double Offset)
{
    /// <summary>Where the label goes, after <c>getTicks</c> moved the first or last one inside the chart.</summary>
    public double? TickCoord { get; init; }

    public bool IsShow { get; init; }
}

/// <summary>An axis' settings, normalized from <see cref="XAxis"/>, <see cref="YAxis"/>, the polar axes, or the implicit default.</summary>
internal sealed class AxisSettings
{
    public required AxisKind Kind { get; init; }
    public required string Id { get; init; }
    public DataKey? DataKey { get; init; }
    public AxisType Type { get; init; }
    public ScaleType Scale { get; init; }
    public AxisDomain? Domain { get; init; }
    public bool AllowDataOverflow { get; init; }
    public bool AllowDecimals { get; init; } = true;
    public bool AllowDuplicatedCategory { get; init; } = true;
    public bool IncludeHidden { get; init; }
    public bool Reversed { get; init; }
    public bool Hide { get; init; }
    public bool Mirror { get; init; }
    public int? TickCount { get; init; }
    public IReadOnlyList<object?>? Ticks { get; init; }
    public NiceTicks NiceTicks { get; init; }
    public AxisPadding Padding { get; init; }
    /// <summary>Where a cartesian axis sits; null for the polar axes.</summary>
    public AxisSide? Side { get; init; }
    public double Height { get; init; }
    public double Width { get; init; }
    public AxisInterval Interval { get; init; } = AxisInterval.PreserveEnd;
    public double MinTickGap { get; init; } = 5;
    public double Angle { get; init; }
    public Func<object?, int, string>? TickFormatter { get; init; }
    public string? Unit { get; init; }
    public bool ShowTick { get; init; } = true;
    public CartesianAxisBase? Cartesian { get; init; }
    public PolarAxisBase? Polar { get; init; }
}

/// <summary>An axis with its scale and ticks.</summary>
internal sealed class AxisModel
{
    public required AxisSettings Settings { get; init; }
    public Scale? Scale { get; set; }
    /// <summary>The scale the axis really uses: never <see cref="ScaleType.Auto"/>.</summary>
    public ScaleType RealScaleType { get; set; }
    public IReadOnlyList<object?>? Domain { get; set; }
    public IReadOnlyList<double>? NiceTicks { get; set; }
    public (double R0, double R1)? Range { get; set; }
    public IReadOnlyList<object?>? CategoricalDomain { get; set; }
    public IReadOnlyList<object?>? DuplicateDomain { get; set; }

    /// <summary>The ticks the axis renders before collision handling (<c>selectTicksOfAxis</c>).</summary>
    public IReadOnlyList<TickItem>? Ticks { get; set; }

    /// <summary>The ticks the series place their points on (<c>selectTicksOfGraphicalItem</c>).</summary>
    public IReadOnlyList<TickItem>? ItemTicks { get; set; }

    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public bool IsCategorical { get; set; }
}

/// <summary>The polar chart's centre, radii and angles.</summary>
internal sealed record PolarViewBox(double Cx, double Cy, double InnerRadius, double OuterRadius, double StartAngle, double EndAngle);

internal sealed class AreaPoint
{
    public double? X { get; set; }
    public double? Y { get; set; }
    public object? Value { get; init; }
    public object? Payload { get; init; }
}

internal sealed class AreaGeometry
{
    public required Area Element { get; init; }
    public IReadOnlyList<AreaPoint> Points { get; init; } = [];
    public double? BaseLineValue { get; init; }
    public IReadOnlyList<AreaPoint>? BaseLine { get; init; }
    public bool IsRange { get; init; }
}

internal sealed class LineGeometry
{
    public required Line Element { get; init; }
    public IReadOnlyList<AreaPoint> Points { get; init; } = [];
}

internal sealed class BarRect
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double StackedBarStart { get; init; }
    public object? Value { get; init; }
    public object? Payload { get; init; }
    public (double X, double Y, double Width, double Height) Background { get; init; }
    public ChartPoint TooltipPosition { get; init; }
    public int OriginalDataIndex { get; init; }
    public Cell? Cell { get; init; }
    public string? Fill { get; init; }
}

internal sealed class BarGeometry
{
    public required Bar Element { get; init; }
    public IReadOnlyList<BarRect> Rects { get; init; } = [];
    public (double X, double Y, double Width, double Height) ParentViewBox { get; init; }
}

internal sealed class SectorItem
{
    public double Cx { get; init; }
    public double Cy { get; init; }
    public double InnerRadius { get; set; }
    public double OuterRadius { get; set; }
    public double StartAngle { get; set; }
    public double EndAngle { get; set; }
    public double MidAngle { get; init; }
    public double MiddleRadius { get; init; }
    public double Percent { get; init; }
    public double PaddingAngle { get; init; }
    public string? Name { get; init; }
    public object? Value { get; init; }
    public object? Payload { get; init; }
    public string? Fill { get; init; }
    public string? Stroke { get; init; }
    public Cell? Cell { get; init; }
    public ChartPoint TooltipPosition { get; init; }
    public (double InnerRadius, double OuterRadius, double StartAngle, double EndAngle)? Background { get; init; }

    public SectorItem With(double startAngle, double endAngle) => new()
    {
        Cx = Cx, Cy = Cy, InnerRadius = InnerRadius, OuterRadius = OuterRadius, StartAngle = startAngle, EndAngle = endAngle,
        MidAngle = MidAngle, MiddleRadius = MiddleRadius, Percent = Percent, PaddingAngle = PaddingAngle, Name = Name,
        Value = Value, Payload = Payload, Fill = Fill, Stroke = Stroke, Cell = Cell, TooltipPosition = TooltipPosition,
        Background = Background,
    };
}

internal sealed class PieGeometry
{
    public required PieBase Element { get; init; }
    public ChartData Data { get; init; } = ChartData.Empty;
    public IReadOnlyList<SectorItem> Sectors { get; init; } = [];
}

internal sealed class RadarPoint
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Cx { get; init; }
    public double Cy { get; init; }
    public double Radius { get; init; }
    public double Angle { get; init; }
    public object? Name { get; init; }
    public object? Value { get; init; }
    public object? Payload { get; init; }
}

internal sealed class RadarGeometry
{
    public required Radar Element { get; init; }
    public IReadOnlyList<RadarPoint> Points { get; init; } = [];
    public IReadOnlyList<RadarPoint> BaseLinePoints { get; init; } = [];
    public bool IsRange { get; init; }
}

internal sealed class RadialBarGeometry
{
    public required RadialBar Element { get; init; }
    public IReadOnlyList<SectorItem> Sectors { get; init; } = [];
}

/// <summary>A tooltip entry before it's matched to the active index: a series and how to read its values.</summary>
internal sealed class TooltipSource
{
    public required SeriesBase Element { get; init; }
    public required SeriesKind Kind { get; init; }

    /// <summary>For pies and radial bars: the payload per data index, from the shapes.</summary>
    public Func<int, IReadOnlyList<TooltipPayloadEntry>?>? ItemPayload { get; init; }

    public Func<int, ChartPoint?>? Position { get; init; }
    public DataKey? DataKey { get; init; }
    public string? Name { get; init; }
    public string? Color { get; init; }
    public string? Fill { get; init; }
    public string? Stroke { get; init; }
    public string? Unit { get; init; }
    public LegendType? Type { get; init; }
}

/// <summary>Everything the chart draws, computed from its elements and options.</summary>
internal sealed class ChartModel
{
    public double Width { get; init; }
    public double Height { get; init; }
    public required Offset Offset { get; init; }
    public ChartLayout Layout { get; init; }
    public Dictionary<(AxisKind Kind, string Id), AxisModel> Axes { get; } = [];
    public List<AreaGeometry> Areas { get; } = [];
    public List<LineGeometry> Lines { get; } = [];
    public List<BarGeometry> Bars { get; } = [];
    public List<PieGeometry> Pies { get; } = [];
    public List<RadarGeometry> Radars { get; } = [];
    public List<RadialBarGeometry> RadialBars { get; } = [];
    public PolarViewBox? PolarViewBox { get; set; }
    public List<TooltipSource> TooltipSources { get; } = [];
    public List<LegendPayloadEntry> LegendPayload { get; } = [];

    /// <summary>The tooltip axis' ticks (<c>selectTooltipAxisTicks</c>).</summary>
    public IReadOnlyList<TickItem>? TooltipTicks { get; set; }

    public AxisModel? TooltipAxis { get; set; }
    public double? TooltipAxisBandSize { get; set; }

    public AxisModel? Axis(AxisKind kind, string id) => Axes.GetValueOrDefault((kind, id));
}
