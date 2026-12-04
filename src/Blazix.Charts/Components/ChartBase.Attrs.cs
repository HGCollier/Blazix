using System.Text.RegularExpressions;
using Blazix.Charts.Core;
using Blazix.Charts.Engine;
using Microsoft.AspNetCore.Components;

namespace Blazix.Charts;

/// <summary>Attribute and layout helpers for <see cref="ChartBase"/>'s rendering.</summary>
public abstract partial class ChartBase
{
    private static class Z
    {
        public const int Grid = -100;
        public const int BarBackground = -50;
        public const int Area = 100;
        public const int CursorRectangle = 200;
        public const int Bar = 300;
        public const int Line = 400;
        public const int Axis = 500;
        public const int Scatter = 600;
        public const int ActiveBar = 1000;
        public const int CursorLine = 1100;
        public const int ActiveDot = 1200;
        public const int Label = 2000;
    }

    private sealed class LayerSet
    {
        private readonly SortedDictionary<int, List<(long Order, int Sub, RenderFragment Fragment)>> _layers = [];
        private readonly HashSet<int> _followTooltip = [];

        /// <summary>Adds a fragment to layer <paramref name="z"/>; <paramref name="followsTooltip"/> marks one drawn differently as the tooltip moves.</summary>
        public void Add(int z, long order, int sub, RenderFragment fragment, bool followsTooltip = false)
        {
            if (!_layers.TryGetValue(z, out var list))
            {
                list = [];
                _layers[z] = list;
            }
            list.Add((order, sub, fragment));
            // The cursor and the active shapes are only there for the tooltip.
            if (followsTooltip || z is Z.CursorRectangle or Z.CursorLine or Z.ActiveBar or Z.ActiveDot)
            {
                _followTooltip.Add(z);
            }
        }

        public IEnumerable<(int Z, bool FollowsTooltip, IEnumerable<RenderFragment> Fragments)> Negative =>
            _layers.Where(l => l.Key < 0).Select(l => (l.Key, _followTooltip.Contains(l.Key), Ordered(l.Value)));

        public IEnumerable<(int Z, bool FollowsTooltip, IEnumerable<RenderFragment> Fragments)> Positive =>
            _layers.Where(l => l.Key > 0).Select(l => (l.Key, _followTooltip.Contains(l.Key), Ordered(l.Value)));

        private static IEnumerable<RenderFragment> Ordered(List<(long Order, int Sub, RenderFragment Fragment)> list) =>
            list.OrderBy(x => x.Order).ThenBy(x => x.Sub).Select(x => x.Fragment);
    }

    private string ClipPathId => Context.ChartId + "-clip";

    /// <summary>
    /// A chart rendered only on the server, in a <see cref="ResponsiveContainer"/>: laid out at its initial size, its
    /// surface scales (through the viewBox) to fit the container, and the legend takes its own room beside it.
    /// </summary>
    private bool Fit => ResponsiveSize is { Fit: true };

    private string WrapperStyle(double width, double height)
    {
        var style = "position: relative; cursor: default;";
        if (Fit)
        {
            style += $" width: 100%; height: 100%; display: flex; flex-direction: {FitDirection(Context.All<Legend>().FirstOrDefault())};";
        }
        else
        {
            if (width > 0)
            {
                style += $" width: {JsNumber.Format(width)}px;";
            }
            if (height > 0)
            {
                style += $" height: {JsNumber.Format(height)}px;";
            }
        }
        return string.IsNullOrEmpty(Style) ? style : style + " " + Style;
    }

    /// <summary>Where a fitted chart's legend goes: after the surface, or before it for a top or left legend.</summary>
    private static string FitDirection(Legend? legend) => legend switch
    {
        { Layout: LegendLayout.Vertical, Align: HorizontalAlign.Left } => "row-reverse",
        { Layout: LegendLayout.Vertical } => "row",
        { VerticalAlign: VerticalAlign.Top } => "column-reverse",
        _ => "column",
    };

    private SvgAttributes SurfaceAttributes(double width, double height)
    {
        var attrs = new SvgAttributes();
        attrs.Merge(AdditionalAttributes);
        // Keyboard navigation needs the browser module, which a chart rendered only on the server never loads.
        var keyboard = AccessibilityLayer && !_staticOnly;
        if (!attrs.ContainsKey("role") && keyboard)
        {
            attrs["role"] = "application";
        }
        if (!attrs.ContainsKey("tabindex") && keyboard)
        {
            attrs["tabindex"] = "0";
        }
        attrs["class"] = Classes.Join("recharts-surface", attrs.GetValueOrDefault("class") as string);
        attrs.Set("width", width).Set("height", height);
        attrs["style"] = Fit
            ? "flex: 1 1 0%; min-width: 0; min-height: 0; width: 100%; height: 100%; display: block;"
            : "width: 100%; height: 100%; display: block;";
        attrs["viewBox"] = $"0 0 {JsNumber.Format(width)} {JsNumber.Format(height)}";
        return attrs;
    }

    /// <summary>A series' SVG presentation attributes: its defaults, then its parameters, then its extra attributes.</summary>
    private static SvgAttributes SeriesAttrs(SeriesBase s, string? fill = null, double? fillOpacity = null, string? stroke = null, double? strokeWidth = null)
    {
        var attrs = new SvgAttributes();
        attrs.Merge(s.AdditionalAttributes);
        attrs.Set("fill", s.Fill ?? fill);
        attrs.Set("fill-opacity", s.FillOpacity ?? fillOpacity);
        attrs.Set("stroke", s.Stroke ?? stroke);
        attrs.Set("stroke-width", s.StrokeWidth ?? strokeWidth);
        attrs.Set("stroke-dasharray", s.StrokeDasharray);
        attrs.Remove("class");
        return attrs;
    }

    private static string? FormatValue(object? value) => value is null ? null : JsNumber.ToDisplayString(value);

    /// <summary><c>getTicksOfAxis(axis, isGrid = true)</c> from recharts.</summary>
    private static List<TickItem> GridTicks(AxisModel axis, IReadOnlyList<object?>? values)
    {
        var scale = axis.Scale!;
        var settings = axis.Settings;
        var offset = settings.Type == AxisType.Category && scale.Bandwidth is { } bw ? bw / 2 : 0;
        var result = new List<TickItem>();
        var ticks = values ?? settings.Ticks ?? axis.NiceTicks?.Cast<object?>().ToList();
        if (ticks is not null)
        {
            for (var i = 0; i < ticks.Count; i++)
            {
                var content = axis.DuplicateDomain is { } dup ? (double)dup.ToList().IndexOf(ticks[i]) : ticks[i];
                if (scale.Map(content) is { } s && double.IsFinite(s))
                {
                    result.Add(new TickItem(s + offset, ticks[i], i));
                }
            }
            return result;
        }
        if (axis is { IsCategorical: true, CategoricalDomain: { } categorical })
        {
            for (var i = 0; i < categorical.Count; i++)
            {
                if (scale.Map(categorical[i]) is { } s && double.IsFinite(s))
                {
                    result.Add(new TickItem(s + offset, categorical[i], i));
                }
            }
            return result;
        }
        if (scale.Ticks(settings.TickCount) is { } numeric)
        {
            for (var i = 0; i < numeric.Count; i++)
            {
                if (scale.Map(numeric[i]) is { } s && double.IsFinite(s))
                {
                    result.Add(new TickItem(s + offset, numeric[i], i));
                }
            }
            return result;
        }
        var domain = scale.Domain;
        for (var i = 0; i < domain.Count; i++)
        {
            if (scale.Map(domain[i]) is { } s && double.IsFinite(s))
            {
                result.Add(new TickItem(s + offset, domain[i], i));
            }
        }
        return result;
    }

    private List<double> GridCoordinates(AxisModel? axis, IReadOnlyList<object?>? values, bool syncWithTicks, double min, double max, ChartModel model)
    {
        if (axis?.Scale is null)
        {
            return [min, max];
        }
        var s = axis.Settings;
        var ticks = TextLayout.GetTicks(Context, GridTicks(axis, values), s.ShowTick, s.Interval, s.MinTickGap,
            s.Side ?? (s.Kind == AxisKind.XAxis ? AxisSide.Bottom : AxisSide.Left),
            s.TickFormatter, s.Unit, s.Angle, (0, 0, model.Width, model.Height), "");
        if (syncWithTicks || values is not null)
        {
            return [.. ticks.Select(t => t.Coordinate)];
        }
        var coordinates = ticks.Select(t => t.Coordinate).ToList();
        if (!coordinates.Contains(min))
        {
            coordinates.Add(min);
        }
        if (!coordinates.Contains(max))
        {
            coordinates.Add(max);
        }
        return coordinates;
    }

    private sealed record AxisTickRender(TickItem Tick, double X1, double Y1, double X2, double Y2, double Tx, double Ty, string Text, int Index);

    private (List<AxisTickRender> Ticks, TextAnchor TextAnchor, VerticalAnchor VerticalAnchor) CartesianTicks(AxisModel axis, ChartModel model)
    {
        var s = axis.Settings;
        var element = s.Cartesian!;
        var fontKey = s.Kind.Name() + ":" + s.Id;
        var side = s.Side ?? AxisSide.Bottom;
        var finalTicks = TextLayout.GetTicks(Context, axis.Ticks, s.ShowTick, s.Interval, s.MinTickGap, side,
            s.TickFormatter, s.Unit, s.Angle, (0, 0, model.Width, model.Height), fontKey);
        var mirror = s.Mirror;
        var textAnchor = element.AdditionalAttributes?.GetValueOrDefault("textAnchor") is string ta && Enum.TryParse<TextAnchor>(ta, true, out var parsed)
            ? parsed
            : side switch
            {
                AxisSide.Left => mirror ? TextAnchor.Start : TextAnchor.End,
                AxisSide.Right => mirror ? TextAnchor.End : TextAnchor.Start,
                _ => TextAnchor.Middle,
            };
        var verticalAnchor = side switch
        {
            AxisSide.Left or AxisSide.Right => VerticalAnchor.Middle,
            AxisSide.Top => mirror ? VerticalAnchor.Start : VerticalAnchor.End,
            _ => mirror ? VerticalAnchor.End : VerticalAnchor.Start,
        };
        var list = new List<AxisTickRender>();
        double x = axis.X, y = axis.Y, width = axis.Width, height = axis.Height;
        var sign = mirror ? -1 : 1;
        var tickSize = element.TickSize;
        var tickMargin = element.TickMargin;
        for (var i = 0; i < finalTicks.Count; i++)
        {
            var data = finalTicks[i];
            var tickCoord = data.TickCoord ?? data.Coordinate;
            double x1, x2, y1, y2, tx, ty;
            switch (side)
            {
                case AxisSide.Top:
                    x1 = x2 = data.Coordinate;
                    y2 = y + (mirror ? 0 : 1) * height;
                    y1 = y2 - sign * tickSize;
                    ty = y1 - sign * tickMargin;
                    tx = tickCoord;
                    break;
                case AxisSide.Left:
                    y1 = y2 = data.Coordinate;
                    x2 = x + (mirror ? 0 : 1) * width;
                    x1 = x2 - sign * tickSize;
                    tx = x1 - sign * tickMargin;
                    ty = tickCoord;
                    break;
                case AxisSide.Right:
                    y1 = y2 = data.Coordinate;
                    x2 = x + (mirror ? 1 : 0) * width;
                    x1 = x2 + sign * tickSize;
                    tx = x1 + sign * tickMargin;
                    ty = tickCoord;
                    break;
                default:
                    x1 = x2 = data.Coordinate;
                    y2 = y + (mirror ? 1 : 0) * height;
                    y1 = y2 + sign * tickSize;
                    ty = y1 + sign * tickMargin;
                    tx = tickCoord;
                    break;
            }
            var text = (s.TickFormatter is not null ? s.TickFormatter(data.Value, i) : JsNumber.ToDisplayString(data.Value)) + (s.Unit ?? "");
            list.Add(new AxisTickRender(data, x1, y1, x2, y2, tx, ty, text, i));
        }
        return (list, textAnchor, verticalAnchor);
    }

    private sealed record LabelPlacement(double X, double Y, TextAnchor TextAnchor, VerticalAnchor VerticalAnchor, double? Width);

    /// <summary><c>getCartesianPosition</c> from recharts (with <c>clamp</c>).</summary>
    private static LabelPlacement CartesianLabelPosition(
        (double X, double Y, double Width, double Height) box, LabelPosition position, double offset,
        (double X, double Y, double Width, double Height)? parent)
    {
        var (x, y, upperWidth, height) = box;
        var lowerWidth = upperWidth;
        var upperX = x;
        var lowerX = x + (upperWidth - lowerWidth) / 2;
        var middleX = (upperX + lowerX) / 2;
        var midHeightWidth = (upperWidth + lowerWidth) / 2;
        var centerX = upperX + upperWidth / 2;
        var verticalSign = height >= 0 ? 1 : -1;
        var verticalOffset = verticalSign * offset;
        var verticalEnd = verticalSign > 0 ? VerticalAnchor.End : VerticalAnchor.Start;
        var verticalStart = verticalSign > 0 ? VerticalAnchor.Start : VerticalAnchor.End;
        var horizontalSign = upperWidth >= 0 ? 1 : -1;
        var horizontalOffset = horizontalSign * offset;
        var horizontalEnd = horizontalSign > 0 ? TextAnchor.End : TextAnchor.Start;
        var horizontalStart = horizontalSign > 0 ? TextAnchor.Start : TextAnchor.End;
        switch (position)
        {
            case LabelPosition.Top:
                return new LabelPlacement(upperX + upperWidth / 2, y - verticalOffset, TextAnchor.Middle, verticalEnd, parent is not null ? upperWidth : null);
            case LabelPosition.Bottom:
                return new LabelPlacement(lowerX + lowerWidth / 2, y + height + verticalOffset, TextAnchor.Middle, verticalStart, parent is not null ? lowerWidth : null);
            case LabelPosition.Left:
            {
                var lx = middleX - horizontalOffset;
                return new LabelPlacement(lx, y + height / 2, horizontalEnd, VerticalAnchor.Middle, parent is { } p ? Math.Max(lx - p.X, 0) : null);
            }
            case LabelPosition.Right:
            {
                var rx = middleX + midHeightWidth + horizontalOffset;
                return new LabelPlacement(rx, y + height / 2, horizontalStart, VerticalAnchor.Middle, parent is { } p ? Math.Max(p.X + p.Width - rx, 0) : null);
            }
        }
        double? sized = parent is not null ? midHeightWidth : null;
        return position switch
        {
            LabelPosition.InsideLeft => new LabelPlacement(middleX + horizontalOffset, y + height / 2, horizontalStart, VerticalAnchor.Middle, sized),
            LabelPosition.InsideRight => new LabelPlacement(middleX + midHeightWidth - horizontalOffset, y + height / 2, horizontalEnd, VerticalAnchor.Middle, sized),
            LabelPosition.InsideTop => new LabelPlacement(upperX + upperWidth / 2, y + verticalOffset, TextAnchor.Middle, verticalStart, sized),
            LabelPosition.InsideBottom => new LabelPlacement(lowerX + lowerWidth / 2, y + height - verticalOffset, TextAnchor.Middle, verticalEnd, sized),
            LabelPosition.InsideTopLeft => new LabelPlacement(upperX + horizontalOffset, y + verticalOffset, horizontalStart, verticalStart, sized),
            LabelPosition.InsideTopRight => new LabelPlacement(upperX + upperWidth - horizontalOffset, y + verticalOffset, horizontalEnd, verticalStart, sized),
            LabelPosition.InsideBottomLeft => new LabelPlacement(lowerX + horizontalOffset, y + height - verticalOffset, horizontalStart, verticalEnd, sized),
            LabelPosition.InsideBottomRight => new LabelPlacement(lowerX + lowerWidth - horizontalOffset, y + height - verticalOffset, horizontalEnd, verticalEnd, sized),
            _ => new LabelPlacement(centerX, y + height / 2, TextAnchor.Middle, VerticalAnchor.Middle, sized),
        };
    }

    /// <summary><c>getAttrsOfPolarLabel</c> from recharts.</summary>
    private static LabelPlacement PolarLabelPosition(LabelViewBox box, LabelPosition position, double offset)
    {
        var midAngle = (box.StartAngle + box.EndAngle) / 2;
        switch (position)
        {
            case LabelPosition.Outside:
            {
                var p = Shapes.PolarToCartesian(box.Cx, box.Cy, box.OuterRadius + offset, midAngle);
                return new LabelPlacement(p.X, p.Y, p.X >= box.Cx ? TextAnchor.Start : TextAnchor.End, VerticalAnchor.Middle, null);
            }
            case LabelPosition.Center:
                return new LabelPlacement(box.Cx, box.Cy, TextAnchor.Middle, VerticalAnchor.Middle, null);
            case LabelPosition.CenterTop:
                return new LabelPlacement(box.Cx, box.Cy, TextAnchor.Middle, VerticalAnchor.Start, null);
            case LabelPosition.CenterBottom:
                return new LabelPlacement(box.Cx, box.Cy, TextAnchor.Middle, VerticalAnchor.End, null);
        }
        var r = (box.InnerRadius + box.OuterRadius) / 2;
        var point = Shapes.PolarToCartesian(box.Cx, box.Cy, r, midAngle);
        return new LabelPlacement(point.X, point.Y, TextAnchor.Middle, VerticalAnchor.Middle, null);
    }

    /// <summary><c>renderRadialLabel</c> from recharts: a label along a sector's arc.</summary>
    private static string RadialLabelPath(LabelViewBox box, LabelPosition position, double offset)
    {
        var radius = (box.InnerRadius + box.OuterRadius) / 2;
        var sign0 = JsNumber.Sign(box.EndAngle - box.StartAngle);
        var deltaAngle = sign0 * Math.Min(Math.Abs(box.EndAngle - box.StartAngle), 360);
        var sign = deltaAngle >= 0 ? 1 : -1;
        const bool clockWise = false;
        double labelAngle;
        bool direction;
        switch (position)
        {
            case LabelPosition.InsideStart:
                labelAngle = box.StartAngle + sign * offset;
                direction = clockWise;
                break;
            case LabelPosition.InsideEnd:
                labelAngle = box.EndAngle - sign * offset;
                direction = !clockWise;
                break;
            default:
                labelAngle = box.EndAngle + sign * offset;
                direction = clockWise;
                break;
        }
        direction = deltaAngle <= 0 ? direction : !direction;
        var start = Shapes.PolarToCartesian(box.Cx, box.Cy, radius, labelAngle);
        var end = Shapes.PolarToCartesian(box.Cx, box.Cy, radius, labelAngle + (direction ? 1 : -1) * 359);
        return $"M{JsNumber.Format(start.X)},{JsNumber.Format(start.Y)} A{JsNumber.Format(radius)},{JsNumber.Format(radius)},0,1,{(direction ? 0 : 1)}, {JsNumber.Format(end.X)},{JsNumber.Format(end.Y)}";
    }

    private string LegendStyle(Legend legend, double chartWidth, double chartHeight)
    {
        var margin = Context.Margin;
        var (boxWidth, boxHeight) = Context.LegendSize;
        var wrapper = legend.WrapperStyle ?? "";
        if (Fit)
        {
            // In the flow beside the surface (see WrapperStyle), at its own size: the chart can't measure it to make room.
            var fit = new List<string> { "flex: none" };
            if (legend.Width is { } fitWidth && fitWidth != 0)
            {
                fit.Add($"width: {JsNumber.Format(fitWidth)}px");
            }
            if (legend.Height is { } fitHeight)
            {
                fit.Add($"height: {JsNumber.Format(fitHeight)}px");
            }
            if (legend.Layout == LegendLayout.Vertical)
            {
                fit.Add(legend.VerticalAlign switch
                {
                    VerticalAlign.Top => "align-self: flex-start",
                    VerticalAlign.Bottom => "align-self: flex-end",
                    _ => "align-self: center",
                });
            }
            var fitStyle = string.Join("; ", fit) + ";";
            return string.IsNullOrEmpty(wrapper) ? fitStyle : fitStyle + " " + wrapper;
        }
        bool Has(string prop) => Regex.IsMatch(wrapper, $@"(^|;|\s){prop}\s*:",
            RegexOptions.None, TimeSpan.FromMilliseconds(100));
        var parts = new List<string> { "position: absolute" };
        var maxWidth = chartWidth - margin.Left - margin.Right;
        string width = "auto", height = "auto";
        if (legend is { Layout: LegendLayout.Vertical, Height: { } h })
        {
            height = $"{JsNumber.Format(h)}px";
        }
        else if (legend.Layout == LegendLayout.Horizontal)
        {
            width = $"{JsNumber.Format(legend.Width is { } w && w != 0 ? w : maxWidth)}px";
        }
        if (width == "auto" && legend.Width is { } lw)
        {
            width = $"{JsNumber.Format(lw)}px";
        }
        if (height == "auto" && legend.Height is { } lh)
        {
            height = $"{JsNumber.Format(lh)}px";
        }
        parts.Add($"width: {width}");
        parts.Add($"height: {height}");
        if (!Has("left") && !Has("right"))
        {
            if (legend is { Align: HorizontalAlign.Center, Layout: LegendLayout.Vertical })
            {
                parts.Add($"left: {JsNumber.Format((chartWidth - boxWidth) / 2)}px");
            }
            else if (legend.Align == HorizontalAlign.Right)
            {
                parts.Add($"right: {JsNumber.Format(margin.Right)}px");
            }
            else
            {
                parts.Add($"left: {JsNumber.Format(margin.Left)}px");
            }
        }
        if (!Has("top") && !Has("bottom"))
        {
            if (legend.VerticalAlign == VerticalAlign.Middle)
            {
                parts.Add($"top: {JsNumber.Format((chartHeight - boxHeight) / 2)}px");
            }
            else if (legend.VerticalAlign == VerticalAlign.Bottom)
            {
                parts.Add($"bottom: {JsNumber.Format(margin.Bottom)}px");
            }
            else
            {
                parts.Add($"top: {JsNumber.Format(margin.Top)}px");
            }
        }
        var style = string.Join("; ", parts) + ";";
        return string.IsNullOrEmpty(wrapper) ? style : style + " " + wrapper;
    }

    private static string? LegendIconPath(LegendType type, out bool isLine, out bool isPlainLine)
    {
        const double size = 32;
        isLine = type == LegendType.Line;
        isPlainLine = type == LegendType.PlainLine;
        return type switch
        {
            LegendType.Line => $"M0,{JsNumber.Format(size / 2)}h{JsNumber.Format(size / 3)} A{JsNumber.Format(size / 6)},{JsNumber.Format(size / 6)},0,1,1,{JsNumber.Format(2 * size / 3)},{JsNumber.Format(size / 2)} H{JsNumber.Format(size)}M{JsNumber.Format(2 * size / 3)},{JsNumber.Format(size / 2)} A{JsNumber.Format(size / 6)},{JsNumber.Format(size / 6)},0,1,1,{JsNumber.Format(size / 3)},{JsNumber.Format(size / 2)}",
            LegendType.Rect => $"M0,{JsNumber.Format(size / 8)}h{JsNumber.Format(size)}v{JsNumber.Format(size * 3 / 4)}h{JsNumber.Format(-size)}z",
            _ => null,
        };
    }

    private static string TooltipItemText(object? value) => value is null ? "" : JsNumber.ToDisplayString(value);
}
