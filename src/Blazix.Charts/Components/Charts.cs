using System.Diagnostics.CodeAnalysis;
using Blazix.Charts.Core;
using Blazix.Charts.Engine;
using Microsoft.AspNetCore.Components;

namespace Blazix.Charts;

/// <summary>A chart with x and y axes (the <c>CartesianChart</c> props in recharts).</summary>
/// <typeparam name="TItem">The type of each data point. Series read its fields by name with <c>DataKey</c>.</typeparam>
public abstract class CartesianChart<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : ChartBase
{
    /// <summary>The data points, one per category.</summary>
    [Parameter] public IEnumerable<TItem>? Data { get; set; }

    /// <summary>Horizontal: categories along x. Vertical: categories down y (set the axes' types to match).</summary>
    [Parameter] public ChartLayout Layout { get; set; } = ChartLayout.Horizontal;

    /// <summary>The gap between bar categories: pixels or a percentage of the band.</summary>
    [Parameter] public Length BarCategoryGap { get; set; } = "10%";

    /// <summary>The gap between bars in the same category.</summary>
    [Parameter] public Length BarGap { get; set; } = 4;

    [Parameter] public Length? BarSize { get; set; }
    [Parameter] public double? MaxBarSize { get; set; }
    [Parameter] public StackOffset StackOffset { get; set; } = StackOffset.None;
    [Parameter] public bool ReverseStackOrder { get; set; }

    /// <summary>Where areas fill down to: a number, or <see cref="AreaBaseValue.DataMin"/> / <see cref="AreaBaseValue.DataMax"/>.</summary>
    [Parameter] public AreaBaseValue? BaseValue { get; set; }

    private protected override void Configure(ChartContext context)
    {
        context.IsPolar = false;
        context.Layout = Layout;
        context.Data = ChartData.From(Data);
        context.BarCategoryGap = BarCategoryGap;
        context.BarGap = BarGap;
        context.BarSize = BarSize;
        context.MaxBarSize = MaxBarSize;
        context.StackOffset = StackOffset;
        context.ReverseStackOrder = ReverseStackOrder;
        context.BaseValue = BaseValue;
    }
}

/// <summary>An area chart (<c>AreaChart</c> in recharts).</summary>
public sealed class AreaChart<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : CartesianChart<TItem>
{
    private protected override ChartKind ChartKind => ChartKind.Area;
}

/// <summary>A bar chart (<c>BarChart</c> in recharts).</summary>
public sealed class BarChart<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : CartesianChart<TItem>
{
    private protected override ChartKind ChartKind => ChartKind.Bar;
    private protected override TooltipEventType[] ValidateTooltipEventTypes => [TooltipEventType.Axis, TooltipEventType.Item];
}

/// <summary>A line chart (<c>LineChart</c> in recharts).</summary>
public sealed class LineChart<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : CartesianChart<TItem>
{
    private protected override ChartKind ChartKind => ChartKind.Line;
}

/// <summary>A chart that mixes areas, bars and lines (<c>ComposedChart</c> in recharts).</summary>
public sealed class ComposedChart<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : CartesianChart<TItem>
{
    private protected override ChartKind ChartKind => ChartKind.Composed;
}

/// <summary>A chart laid out around a center (the <c>PolarChart</c> props in recharts).</summary>
public abstract class PolarChartBase : ChartBase
{
    /// <summary>The center's x: pixels or a percentage of the width.</summary>
    [Parameter] public Length Cx { get; set; } = "50%";

    /// <summary>The center's y: pixels or a percentage of the height.</summary>
    [Parameter] public Length Cy { get; set; } = "50%";

    [Parameter] public Length InnerRadius { get; set; } = 0;
    [Parameter] public Length OuterRadius { get; set; } = "80%";

    /// <summary>Where the chart's circle starts, in degrees counterclockwise from 3 o'clock.</summary>
    [Parameter] public double? StartAngle { get; set; }

    [Parameter] public double? EndAngle { get; set; }

    [Parameter] public Length BarCategoryGap { get; set; } = "10%";
    [Parameter] public Length BarGap { get; set; } = 4;
    [Parameter] public Length? BarSize { get; set; }
    [Parameter] public double? MaxBarSize { get; set; }
    [Parameter] public StackOffset StackOffset { get; set; } = StackOffset.None;
    [Parameter] public bool ReverseStackOrder { get; set; }

    private protected abstract ChartLayout PolarLayout { get; }
    private protected abstract double DefaultStartAngle { get; }
    private protected abstract double DefaultEndAngle { get; }
    private protected virtual ChartData PolarData => ChartData.Empty;

    private protected override void Configure(ChartContext context)
    {
        context.IsPolar = true;
        context.Layout = PolarLayout;
        context.Data = PolarData;
        context.Cx = Cx;
        context.Cy = Cy;
        context.InnerRadius = InnerRadius;
        context.OuterRadius = OuterRadius;
        context.StartAngle = StartAngle ?? DefaultStartAngle;
        context.EndAngle = EndAngle ?? DefaultEndAngle;
        context.BarCategoryGap = BarCategoryGap;
        context.BarGap = BarGap;
        context.BarSize = BarSize;
        context.MaxBarSize = MaxBarSize;
        context.StackOffset = StackOffset;
        context.ReverseStackOrder = ReverseStackOrder;
    }
}

/// <summary>A pie or donut chart (<c>PieChart</c> in recharts). Its <see cref="Pie{TItem}"/>s carry the data.</summary>
public sealed class PieChart : PolarChartBase
{
    private protected override ChartKind ChartKind => ChartKind.Pie;
    private protected override TooltipEventType DefaultTooltipEventType => TooltipEventType.Item;
    private protected override TooltipEventType[] ValidateTooltipEventTypes => [TooltipEventType.Item];
    private protected override ChartLayout PolarLayout => ChartLayout.Centric;
    private protected override double DefaultStartAngle => 0;
    private protected override double DefaultEndAngle => 360;
}

/// <summary>A radar (spider) chart (<c>RadarChart</c> in recharts).</summary>
public sealed class RadarChart<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : PolarChartBase
{
    [Parameter] public IEnumerable<TItem>? Data { get; set; }

    /// <summary>Centric (the default): categories go around. Radial: they go outward.</summary>
    [Parameter] public ChartLayout Layout { get; set; } = ChartLayout.Centric;

    private protected override ChartKind ChartKind => ChartKind.Radar;
    private protected override ChartLayout PolarLayout => Layout;
    private protected override double DefaultStartAngle => 90;
    private protected override double DefaultEndAngle => -270;
    private protected override ChartData PolarData => ChartData.From(Data);
}

/// <summary>A radial bar chart (<c>RadialBarChart</c> in recharts).</summary>
public sealed class RadialBarChart<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : PolarChartBase
{
    [Parameter] public IEnumerable<TItem>? Data { get; set; }

    /// <summary>Radial (the default): bars stack outward. Centric: they go around.</summary>
    [Parameter] public ChartLayout Layout { get; set; } = ChartLayout.Radial;

    private protected override ChartKind ChartKind => ChartKind.RadialBar;
    private protected override TooltipEventType[] ValidateTooltipEventTypes => [TooltipEventType.Axis, TooltipEventType.Item];
    private protected override ChartLayout PolarLayout => Layout;
    private protected override double DefaultStartAngle => 0;
    private protected override double DefaultEndAngle => 360;
    private protected override ChartData PolarData => ChartData.From(Data);
}
