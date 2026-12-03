namespace Blazix.Registry;

#pragma warning disable S2094 // Aliases, as shadcn's ChartTooltip and ChartLegend are recharts' Tooltip and Legend.
/// <summary>The chart's tooltip. Give it a <see cref="ChartTooltipContent"/> as its <c>Content</c>.</summary>
public class ChartTooltip : Blazix.Charts.Tooltip;

/// <summary>The chart's legend. Give it a <see cref="ChartLegendContent"/> as its <c>Content</c>.</summary>
public class ChartLegend : Blazix.Charts.Legend;
#pragma warning restore S2094
