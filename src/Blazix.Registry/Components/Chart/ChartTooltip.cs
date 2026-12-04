using Blazix.Charts;
using RechartsTooltip = Blazix.Charts.Tooltip;

namespace Blazix.Registry;

#pragma warning disable S2094 // Aliases of Tooltip and Legend from recharts, as shadcn's ChartTooltip and ChartLegend are.
/// <summary>The chart's tooltip. Give it a <see cref="ChartTooltipContent"/> as its <c>Content</c>.</summary>
public class ChartTooltip : RechartsTooltip;

/// <summary>The chart's legend. Give it a <see cref="ChartLegendContent"/> as its <c>Content</c>.</summary>
public class ChartLegend : Legend;
#pragma warning restore S2094
