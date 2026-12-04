# Blazix.Charts

Composable SVG charts for Blazor, ported from [recharts](https://recharts.org) 3: area, bar, line, composed, pie, radar and
radial bar charts, with axes, grids, tooltips, legends and labels.

```razor
<ResponsiveContainer InitialDimension="new ChartSize(320, 200)">
    <BarChart Data="data">
        <CartesianGrid Vertical="false" />
        <XAxis DataKey="month" TickLine="false" AxisLine="false" />
        <Tooltip />
        <Bar DataKey="desktop" Fill="var(--color-desktop)" Radius="4" />
    </BarChart>
</ResponsiveContainer>
```

Layout (scales, ticks, stacking, shapes) runs in C#, so charts prerender. A small JavaScript module, loaded on demand,
measures text and containers, tracks the pointer and keyboard, and places the tooltip.

With static server rendering, where that module never loads, a chart in a `ResponsiveContainer` is laid out at its
`InitialDimension` and scales to fit the container, with its legend beside it. The tooltip needs an interactive render
mode.

See [blazix-ui.com/docs/components/chart](https://blazix-ui.com/docs/components/chart) for the styled `chart` component
that `dnx Blazix.Cli add chart` copies, which builds on this package.
