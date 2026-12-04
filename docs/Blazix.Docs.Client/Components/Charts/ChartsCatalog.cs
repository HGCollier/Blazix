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
            new ChartEntry("chart-area-interactive", FullWidth: true),
            new ChartEntry("chart-area-default"),
            new ChartEntry("chart-area-linear"),
            new ChartEntry("chart-area-step"),
            new ChartEntry("chart-area-legend"),
            new ChartEntry("chart-area-stacked"),
            new ChartEntry("chart-area-stacked-expand"),
            new ChartEntry("chart-area-icons"),
            new ChartEntry("chart-area-gradient"),
            new ChartEntry("chart-area-axes"),
        ]),
        new("bar", "Bar Charts",
        [
            new ChartEntry("chart-bar-interactive", FullWidth: true),
            new ChartEntry("chart-bar-default"),
            new ChartEntry("chart-bar-horizontal"),
            new ChartEntry("chart-bar-multiple"),
            new ChartEntry("chart-bar-stacked"),
            new ChartEntry("chart-bar-label"),
            new ChartEntry("chart-bar-label-custom"),
            new ChartEntry("chart-bar-mixed"),
            new ChartEntry("chart-bar-active"),
            new ChartEntry("chart-bar-negative"),
        ]),
        new("line", "Line Charts",
        [
            new ChartEntry("chart-line-interactive", FullWidth: true),
            new ChartEntry("chart-line-default"),
            new ChartEntry("chart-line-linear"),
            new ChartEntry("chart-line-step"),
            new ChartEntry("chart-line-multiple"),
            new ChartEntry("chart-line-dots"),
            new ChartEntry("chart-line-dots-custom"),
            new ChartEntry("chart-line-dots-colors"),
            new ChartEntry("chart-line-label"),
            new ChartEntry("chart-line-label-custom"),
        ]),
        new("pie", "Pie Charts",
        [
            new ChartEntry("chart-pie-simple"),
            new ChartEntry("chart-pie-separator-none"),
            new ChartEntry("chart-pie-label"),
            new ChartEntry("chart-pie-label-custom"),
            new ChartEntry("chart-pie-label-list"),
            new ChartEntry("chart-pie-legend"),
            new ChartEntry("chart-pie-donut"),
            new ChartEntry("chart-pie-donut-active"),
            new ChartEntry("chart-pie-donut-text"),
            new ChartEntry("chart-pie-stacked"),
            new ChartEntry("chart-pie-interactive"),
        ]),
        new("radar", "Radar Charts",
        [
            new ChartEntry("chart-radar-default"),
            new ChartEntry("chart-radar-dots"),
            new ChartEntry("chart-radar-lines-only"),
            new ChartEntry("chart-radar-label-custom"),
            new ChartEntry("chart-radar-grid-custom"),
            new ChartEntry("chart-radar-grid-none"),
            new ChartEntry("chart-radar-grid-circle"),
            new ChartEntry("chart-radar-grid-circle-no-lines"),
            new ChartEntry("chart-radar-grid-circle-fill"),
            new ChartEntry("chart-radar-grid-fill"),
            new ChartEntry("chart-radar-multiple"),
            new ChartEntry("chart-radar-legend"),
            new ChartEntry("chart-radar-icons"),
            new ChartEntry("chart-radar-radius"),
        ]),
        new("radial", "Radial Charts",
        [
            new ChartEntry("chart-radial-simple"),
            new ChartEntry("chart-radial-label"),
            new ChartEntry("chart-radial-grid"),
            new ChartEntry("chart-radial-text"),
            new ChartEntry("chart-radial-shape"),
            new ChartEntry("chart-radial-stacked"),
        ]),
        new("tooltip", "Tooltips",
        [
            new ChartEntry("chart-tooltip-default"),
            new ChartEntry("chart-tooltip-indicator-line"),
            new ChartEntry("chart-tooltip-indicator-none"),
            new ChartEntry("chart-tooltip-label-custom"),
            new ChartEntry("chart-tooltip-label-formatter"),
            new ChartEntry("chart-tooltip-label-none"),
            new ChartEntry("chart-tooltip-formatter"),
            new ChartEntry("chart-tooltip-icons"),
            new ChartEntry("chart-tooltip-advanced"),
        ]),
    ];

    public static ChartGroup? Find(string type) => Groups.FirstOrDefault(group => group.Type == type);
}
