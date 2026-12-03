using Blazix.Charts.Core;
using Blazix.Charts.Engine;

namespace Blazix.Charts;

/// <summary>Per-frame geometry: each series interpolated from what it last drew toward its target, as recharts animates.</summary>
public abstract partial class ChartBase
{
    private sealed class DoublesComparer : IEqualityComparer<object>
    {
        public static readonly DoublesComparer Instance = new();

        public new bool Equals(object? x, object? y) => x is double[] a && y is double[] b && a.AsSpan().SequenceEqual(b);

        public int GetHashCode(object obj) => 0;
    }

    private static double[] Signature(IEnumerable<double?> values) => values.Select(v => v ?? double.NaN).ToArray();

    private static double AnimationDuration(SeriesBase series, double fallback) => series.AnimationDuration ?? fallback;

    // ---------------------------------------------------------------- area

    internal sealed record AreaFrame(
        IReadOnlyList<AreaPoint> Points, double? BaseLineValue, IReadOnlyList<AreaPoint>? BaseLine, double? ClipAlpha, bool ShowLabels);

    private AreaFrame AreaStep(AreaGeometry geometry, bool browser)
    {
        var area = geometry.Element;
        var signature = Signature(geometry.Points.SelectMany(p => new[] { p.X, p.Y })
            .Concat(geometry.BaseLine?.SelectMany(p => new[] { p.X, p.Y }) ?? [geometry.BaseLineValue]));
        var (t, clock) = Context.Animate("area:" + area.SeriesId, signature, DoublesComparer.Instance, area.IsAnimationActive,
            area.AnimationBegin ?? 0, AnimationDuration(area, 1500), area.AnimationEasing, browser);
        var showLabels = !clock.Running;
        if (clock.Previous is AreaFrame prev)
        {
            var factor = (double)prev.Points.Count / Math.Max(1, geometry.Points.Count);
            var points = t >= 1 ? geometry.Points : geometry.Points.Select((p, i) =>
            {
                var prevIndex = (int)Math.Floor(i * factor);
                return prevIndex < prev.Points.Count
                    ? new AreaPoint { X = Easing.Interpolate(prev.Points[prevIndex].X, p.X, t), Y = Easing.Interpolate(prev.Points[prevIndex].Y, p.Y, t), Value = p.Value, Payload = p.Payload }
                    : p;
            }).ToList();
            double? baseValue = null;
            IReadOnlyList<AreaPoint>? baseLine = null;
            if (geometry.BaseLine is null)
            {
                baseValue = Easing.Interpolate(prev.BaseLineValue ?? 0, geometry.BaseLineValue ?? 0, t);
            }
            else
            {
                baseLine = geometry.BaseLine.Select((p, i) =>
                {
                    var prevIndex = (int)Math.Floor(i * factor);
                    return prev.BaseLine is not null && prevIndex < prev.BaseLine.Count
                        ? new AreaPoint { X = Easing.Interpolate(prev.BaseLine[prevIndex].X, p.X, t), Y = Easing.Interpolate(prev.BaseLine[prevIndex].Y, p.Y, t), Payload = p.Payload }
                        : p;
                }).ToList();
            }
            var frame = new AreaFrame(points, baseValue, baseLine, null, showLabels);
            if (t > 0)
            {
                clock.LastRendered = frame;
            }
            return frame;
        }
        // Animating in the browser keeps the entry clip in place (fully open) for charts.js to close and reopen.
        var entry = new AreaFrame(geometry.Points, geometry.BaseLineValue, geometry.BaseLine, browser ? 1 : clock.Active ? t : null, showLabels);
        if (t > 0)
        {
            clock.LastRendered = entry with { ClipAlpha = null };
        }
        return entry;
    }

    /// <summary>recharts' <c>ClipRect</c>: the area's entry animation reveals it from the start of the category axis.</summary>
    private (double X, double Y, double Width, double Height)? AreaClipRect(AreaFrame frame, AreaGeometry geometry)
    {
        var points = frame.Points;
        var extra = geometry.Element.StrokeWidth is { } sw ? (int)sw : 1;
        if (Context.Layout == ChartLayout.Vertical)
        {
            if (points.Count == 0 || points[0].Y is not { } startY || points[^1].Y is not { } endY)
            {
                return null;
            }
            var height = frame.ClipAlpha!.Value * Math.Abs(startY - endY);
            var maxX = points.Max(p => p.X ?? 0);
            if (frame.BaseLineValue is { } b)
            {
                maxX = Math.Max(b, maxX);
            }
            else if (frame.BaseLine is { Count: > 0 } bl)
            {
                maxX = Math.Max(bl.Max(p => p.X ?? 0), maxX);
            }
            return (0, startY < endY ? startY : startY - height, maxX + extra, Math.Floor(height));
        }
        if (points.Count == 0 || points[0].X is not { } startX || points[^1].X is not { } endX)
        {
            return null;
        }
        var width = frame.ClipAlpha!.Value * Math.Abs(startX - endX);
        var maxY = points.Max(p => p.Y ?? 0);
        if (frame.BaseLineValue is { } baseValue)
        {
            maxY = Math.Max(baseValue, maxY);
        }
        else if (frame.BaseLine is { Count: > 0 } bl)
        {
            maxY = Math.Max(bl.Max(p => p.Y ?? 0), maxY);
        }
        return (startX < endX ? startX : startX - width, 0, width, Math.Floor(maxY + extra));
    }

    // ---------------------------------------------------------------- line

    internal sealed record LineFrame(IReadOnlyList<AreaPoint> Points, string? StrokeDasharray, bool ShowLabels);

    private LineFrame LineStep(LineGeometry geometry, ChartModel model, bool browser)
    {
        var line = geometry.Element;
        var signature = Signature(geometry.Points.SelectMany(p => new[] { p.X, p.Y }));
        var (t, clock) = Context.Animate("line:" + line.SeriesId, signature, DoublesComparer.Instance, line.IsAnimationActive,
            line.AnimationBegin ?? 0, AnimationDuration(line, 1500), line.AnimationEasing, browser);
        var showLabels = !clock.Running;
        if (browser)
        {
            // charts.js draws the line along its length, measuring it itself.
            return new LineFrame(geometry.Points, line.StrokeDasharray, showLabels);
        }
        var path = Shapes.CurvePath(line.Type, geometry.Points.Select(p => new NullablePoint(p.X, p.Y)).ToList(), Context.Layout, line.ConnectNulls);
        var totalLength = Shapes.PathLength(path) + 1;
        var startingPoint = clock.StartingPoint;
        var curLength = Math.Min(Easing.Interpolate(startingPoint, totalLength + startingPoint, t), totalLength);
        string? dasharray;
        if (Context.AnimationsAllowed(line.IsAnimationActive))
        {
            dasharray = line.StrokeDasharray is { } pattern
                ? PatternDasharray(curLength, totalLength, pattern)
                : $"{JsNumber.Format(curLength)}px {JsNumber.Format(totalLength)}px";
        }
        else
        {
            dasharray = line.StrokeDasharray;
        }
        if (t > 0 && totalLength > 0)
        {
            clock.LongestAnimatedLength = Math.Max(clock.LongestAnimatedLength, curLength);
        }
        IReadOnlyList<AreaPoint> points = geometry.Points;
        if (clock.Previous is IReadOnlyList<AreaPoint> prev && t < 1)
        {
            var factor = (double)prev.Count / Math.Max(1, geometry.Points.Count);
            points = geometry.Points.Select((p, i) =>
            {
                var prevIndex = (int)Math.Floor(i * factor);
                if (prevIndex < prev.Count)
                {
                    return new AreaPoint { X = Easing.Interpolate(prev[prevIndex].X, p.X, t), Y = Easing.Interpolate(prev[prevIndex].Y, p.Y, t), Value = p.Value, Payload = p.Payload };
                }
                if (line.AnimateNewValues)
                {
                    return new AreaPoint { X = Easing.Interpolate(model.Offset.Width * 2, p.X, t), Y = Easing.Interpolate(model.Offset.Height / 2, p.Y, t), Value = p.Value, Payload = p.Payload };
                }
                return p;
            }).ToList();
        }
        if (t > 0 && totalLength > 0)
        {
            clock.LastRendered = points;
        }
        return new LineFrame(points, dasharray, showLabels);
    }

    /// <summary>recharts' <c>getStrokeDasharray</c>: a dashed line's pattern, cut off at the drawn length.</summary>
    private static string PatternDasharray(double length, double totalLength, string pattern)
    {
        var lines = pattern.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(s => double.TryParse(s.Replace("px", "", StringComparison.Ordinal), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0)
            .ToList();
        var lineLength = lines.Sum();
        if (lineLength == 0)
        {
            return $"{JsNumber.Format(length)}px {JsNumber.Format(totalLength)}px";
        }
        var count = (int)Math.Floor(length / lineLength);
        var remainLength = length % lineLength;
        var remainLines = new List<double>();
        double sum = 0;
        for (var i = 0; i < lines.Count; sum += lines[i], ++i)
        {
            if (sum + lines[i] > remainLength)
            {
                remainLines = [.. lines.Take(i), remainLength - sum];
                break;
            }
        }
        var unit = lines.Count % 2 != 0 ? [.. lines, 0] : lines;
        var result = new List<double>();
        for (var i = 0; i < count; i++)
        {
            result.AddRange(unit);
        }
        result.AddRange(remainLines);
        result.AddRange(remainLines.Count % 2 == 0 ? [0, totalLength] : [totalLength]);
        return string.Join(", ", result.Select(v => JsNumber.Format(v) + "px"));
    }

    // ---------------------------------------------------------------- bar

    internal sealed record BarFrame(IReadOnlyList<BarRect> Rects, bool ShowLabels);

    private BarFrame BarStep(BarGeometry geometry, bool browser)
    {
        var bar = geometry.Element;
        var signature = Signature(geometry.Rects.SelectMany(r => new double?[] { r.X, r.Y, r.Width, r.Height }));
        var (t, clock) = Context.Animate("bar:" + bar.SeriesId, signature, DoublesComparer.Instance, bar.IsAnimationActive,
            bar.AnimationBegin ?? 0, AnimationDuration(bar, 400), bar.AnimationEasing, browser);
        var prev = clock.Previous as IReadOnlyList<BarRect>;
        var horizontal = Context.Layout == ChartLayout.Horizontal;
        IReadOnlyList<BarRect> rects = t >= 1 ? geometry.Rects : geometry.Rects.Select((r, i) =>
        {
            var copy = Copy(r);
            if (prev is not null && i < prev.Count)
            {
                copy.X = Easing.Interpolate(prev[i].X, r.X, t);
                copy.Y = Easing.Interpolate(prev[i].Y, r.Y, t);
                copy.Width = Easing.Interpolate(prev[i].Width, r.Width, t);
                copy.Height = Easing.Interpolate(prev[i].Height, r.Height, t);
            }
            else if (horizontal)
            {
                copy.Height = Easing.Interpolate(0, r.Height, t);
                copy.Y = Easing.Interpolate(r.StackedBarStart, r.Y, t);
            }
            else
            {
                copy.Width = Easing.Interpolate(0, r.Width, t);
                copy.X = Easing.Interpolate(r.StackedBarStart, r.X, t);
            }
            return copy;
        }).ToList();
        if (t > 0)
        {
            clock.LastRendered = rects;
        }
        return new BarFrame(rects, !clock.Running);
    }

    private static BarRect Copy(BarRect r) => new()
    {
        X = r.X, Y = r.Y, Width = r.Width, Height = r.Height, StackedBarStart = r.StackedBarStart, Value = r.Value,
        Payload = r.Payload, Background = r.Background, TooltipPosition = r.TooltipPosition, OriginalDataIndex = r.OriginalDataIndex,
        Cell = r.Cell, Fill = r.Fill,
    };

    // ---------------------------------------------------------------- pie

    internal sealed record SectorFrame(IReadOnlyList<SectorItem> Sectors, bool ShowLabels);

    private SectorFrame PieStep(PieGeometry geometry, bool browser)
    {
        var pie = geometry.Element;
        var signature = Signature(geometry.Sectors.SelectMany(s => new double?[] { s.Cx, s.Cy, s.InnerRadius, s.OuterRadius, s.StartAngle, s.EndAngle }));
        var (t, clock) = Context.Animate("pie:" + pie.SeriesId, signature, DoublesComparer.Instance, pie.IsAnimationActive,
            pie.AnimationBegin ?? 400, AnimationDuration(pie, 1500), pie.AnimationEasing, browser);
        var prev = clock.Previous as IReadOnlyList<SectorItem>;
        var step = new List<SectorItem>();
        var curAngle = geometry.Sectors.Count > 0 ? geometry.Sectors[0].StartAngle : 0;
        for (var i = 0; i < geometry.Sectors.Count; i++)
        {
            var entry = geometry.Sectors[i];
            var paddingAngle = i > 0 ? entry.PaddingAngle : 0;
            double angle;
            if (prev is not null && i < prev.Count)
            {
                angle = Easing.Interpolate(prev[i].EndAngle - prev[i].StartAngle, entry.EndAngle - entry.StartAngle, t);
            }
            else
            {
                angle = Easing.Interpolate(0, entry.EndAngle - entry.StartAngle, t);
            }
            var latest = entry.With(curAngle + paddingAngle, curAngle + angle + paddingAngle);
            step.Add(latest);
            curAngle = latest.EndAngle;
        }
        clock.LastRendered = step;
        return new SectorFrame(step, !clock.Running);
    }

    // ---------------------------------------------------------------- radar

    internal sealed record RadarFrame(IReadOnlyList<RadarPoint> Points, IReadOnlyList<RadarPoint> BaseLine, bool ShowLabels);

    private RadarFrame RadarStep(RadarGeometry geometry, bool browser)
    {
        var radar = geometry.Element;
        var signature = Signature(geometry.Points.SelectMany(p => new double?[] { p.X, p.Y }).Concat(geometry.BaseLinePoints.SelectMany(p => new double?[] { p.X, p.Y })));
        var (t, clock) = Context.Animate("radar:" + radar.SeriesId, signature, DoublesComparer.Instance, radar.IsAnimationActive,
            radar.AnimationBegin ?? 0, AnimationDuration(radar, 1500), radar.AnimationEasing, browser);
        var prev = clock.Previous as RadarFrame;
        IReadOnlyList<RadarPoint> Interpolate(IReadOnlyList<RadarPoint> points, IReadOnlyList<RadarPoint>? previous)
        {
            if (t >= 1)
            {
                return points;
            }
            var factor = previous is null ? 0 : (double)previous.Count / Math.Max(1, points.Count);
            return points.Select((p, i) =>
            {
                var prevPoint = previous is not null && (int)Math.Floor(i * factor) < previous.Count ? previous[(int)Math.Floor(i * factor)] : null;
                return new RadarPoint
                {
                    X = prevPoint is not null ? Easing.Interpolate(prevPoint.X, p.X, t) : Easing.Interpolate(p.Cx, p.X, t),
                    Y = prevPoint is not null ? Easing.Interpolate(prevPoint.Y, p.Y, t) : Easing.Interpolate(p.Cy, p.Y, t),
                    Cx = p.Cx, Cy = p.Cy, Radius = p.Radius, Angle = p.Angle, Name = p.Name, Value = p.Value, Payload = p.Payload,
                };
            }).ToList();
        }
        var frame = new RadarFrame(Interpolate(geometry.Points, prev?.Points), Interpolate(geometry.BaseLinePoints, prev?.BaseLine), !clock.Running);
        if (t > 0)
        {
            clock.LastRendered = frame;
        }
        return frame;
    }

    // ---------------------------------------------------------------- radial bar

    private SectorFrame RadialBarStep(RadialBarGeometry geometry, bool browser)
    {
        var radialBar = geometry.Element;
        var signature = Signature(geometry.Sectors.SelectMany(s => new double?[] { s.InnerRadius, s.OuterRadius, s.StartAngle, s.EndAngle }));
        var (t, clock) = Context.Animate("radialBar:" + radialBar.SeriesId, signature, DoublesComparer.Instance, radialBar.IsAnimationActive,
            radialBar.AnimationBegin ?? 0, AnimationDuration(radialBar, 1500), radialBar.AnimationEasing, browser);
        var prev = clock.Previous as IReadOnlyList<SectorItem>;
        IReadOnlyList<SectorItem> sectors = t >= 1 ? geometry.Sectors : geometry.Sectors.Select((s, i) =>
            prev is not null && i < prev.Count
                ? s.With(Easing.Interpolate(prev[i].StartAngle, s.StartAngle, t), Easing.Interpolate(prev[i].EndAngle, s.EndAngle, t))
                : s.With(s.StartAngle, Easing.Interpolate(s.StartAngle, s.EndAngle, t))).ToList();
        if (t > 0)
        {
            clock.LastRendered = sectors;
        }
        return new SectorFrame(sectors, !clock.Running);
    }
}
