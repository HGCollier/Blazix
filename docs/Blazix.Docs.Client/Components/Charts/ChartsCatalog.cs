namespace Blazix.Docs.Components.Charts;

/// <summary>One chart on the charts page: its example name ("chart-area-default"), and whether it spans the grid.</summary>
internal sealed record ChartEntry(string Name, bool FullWidth = false);

/// <summary>A tab on the charts page: its path segment ("area"), its title and its charts.</summary>
internal sealed record ChartGroup(string Type, string Title, IReadOnlyList<ChartEntry> Charts);

/// <summary>The charts page's charts, by type, in shadcn's order (apps/v4/app/(app)/charts/charts.tsx).</summary>
internal static class ChartsCatalog
{
    public static readonly IReadOnlyList<ChartGroup> Groups =
    [
        new("area", "Area Charts",
        [
            new("chart-area-interactive", FullWidth: true),
            new("chart-area-default"),
            new("chart-area-linear"),
            new("chart-area-step"),
            new("chart-area-legend"),
            new("chart-area-stacked"),
            new("chart-area-stacked-expand"),
            new("chart-area-icons"),
            new("chart-area-gradient"),
            new("chart-area-axes"),
        ]),
        new("bar", "Bar Charts",
        [
            new("chart-bar-interactive", FullWidth: true),
            new("chart-bar-default"),
            new("chart-bar-horizontal"),
            new("chart-bar-multiple"),
            new("chart-bar-stacked"),
            new("chart-bar-label"),
            new("chart-bar-label-custom"),
            new("chart-bar-mixed"),
            new("chart-bar-active"),
            new("chart-bar-negative"),
        ]),
        new("line", "Line Charts",
        [
            new("chart-line-interactive", FullWidth: true),
            new("chart-line-default"),
            new("chart-line-linear"),
            new("chart-line-step"),
            new("chart-line-multiple"),
            new("chart-line-dots"),
            new("chart-line-dots-custom"),
            new("chart-line-dots-colors"),
            new("chart-line-label"),
            new("chart-line-label-custom"),
        ]),
        new("pie", "Pie Charts",
        [
            new("chart-pie-simple"),
            new("chart-pie-separator-none"),
            new("chart-pie-label"),
            new("chart-pie-label-custom"),
            new("chart-pie-label-list"),
            new("chart-pie-legend"),
            new("chart-pie-donut"),
            new("chart-pie-donut-active"),
            new("chart-pie-donut-text"),
            new("chart-pie-stacked"),
            new("chart-pie-interactive"),
        ]),
        new("radar", "Radar Charts",
        [
            new("chart-radar-default"),
            new("chart-radar-dots"),
            new("chart-radar-lines-only"),
            new("chart-radar-label-custom"),
            new("chart-radar-grid-custom"),
            new("chart-radar-grid-none"),
            new("chart-radar-grid-circle"),
            new("chart-radar-grid-circle-no-lines"),
            new("chart-radar-grid-circle-fill"),
            new("chart-radar-grid-fill"),
            new("chart-radar-multiple"),
            new("chart-radar-legend"),
            new("chart-radar-icons"),
            new("chart-radar-radius"),
        ]),
        new("radial", "Radial Charts",
        [
            new("chart-radial-simple"),
            new("chart-radial-label"),
            new("chart-radial-grid"),
            new("chart-radial-text"),
            new("chart-radial-shape"),
            new("chart-radial-stacked"),
        ]),
        new("tooltip", "Tooltips",
        [
            new("chart-tooltip-default"),
            new("chart-tooltip-indicator-line"),
            new("chart-tooltip-indicator-none"),
            new("chart-tooltip-label-custom"),
            new("chart-tooltip-label-formatter"),
            new("chart-tooltip-label-none"),
            new("chart-tooltip-formatter"),
            new("chart-tooltip-icons"),
            new("chart-tooltip-advanced"),
        ]),
    ];

    public static ChartGroup? Find(string type) => Groups.FirstOrDefault(group => group.Type == type);
}
