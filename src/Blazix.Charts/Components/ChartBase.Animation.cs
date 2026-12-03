using System.Text;
using System.Text.Json;
using Blazix.Charts.Core;
using Blazix.Charts.Engine;

namespace Blazix.Charts;

/// <summary>
/// The <c>data-anim</c> descriptions charts.js animates from: each shape's target geometry, with its series' timing.
/// C# renders the target once; the browser interpolates toward it from what it last drew (or, the first time, from
/// recharts' entry state), so animation frames never round-trip through .NET.
/// </summary>
public abstract partial class ChartBase
{
    private readonly HashSet<SeriesBase> _browserAnimated = [];

    private bool InBrowser(SeriesBase series) => _browserAnimated.Contains(series);

    /// <summary>Whether a series animates in the browser this render; remembered for its shapes and labels.</summary>
    private bool Browser(SeriesBase series, bool customShape)
    {
        var browser = Context.AnimatesInBrowser(series.IsAnimationActive, customShape);
        if (browser)
        {
            _browserAnimated.Add(series);
        }
        return browser;
    }

    private static string N(double? value) => value is { } v && double.IsFinite(v) ? JsNumber.Format(v) : "null";

    private static string Str(string? value) => value is null ? "null" : "\"" + JsonEncodedText.Encode(value).ToString() + "\"";

    private static string EasingName(AnimationEasing easing) => easing switch
    {
        AnimationEasing.Linear => "linear",
        AnimationEasing.EaseIn => "ease-in",
        AnimationEasing.EaseOut => "ease-out",
        AnimationEasing.EaseInOut => "ease-in-out",
        AnimationEasing.Spring => "spring",
        _ => "ease",
    };

    private static StringBuilder Begin(SeriesBase series, string kind, string id, double duration, double begin)
    {
        var sb = new StringBuilder("{\"k\":\"").Append(kind).Append("\",\"s\":").Append(Str(series.SeriesId))
            .Append(",\"id\":").Append(Str(id))
            .Append(",\"d\":").Append(N(series.AnimationDuration ?? duration))
            .Append(",\"bg\":").Append(N(series.AnimationBegin ?? begin))
            .Append(",\"e\":\"").Append(EasingName(series.AnimationEasing)).Append('"');
        return sb;
    }

    private static string PointsJson(IEnumerable<(double? X, double? Y)> points) =>
        "[" + string.Join(',', points.Select(p => p.X is { } x && p.Y is { } y && double.IsFinite(x) && double.IsFinite(y) ? $"[{N(x)},{N(y)}]" : "null")) + "]";

    private static string Radius(RectRadius radius) =>
        radius.Corners is { } c ? "[" + string.Join(',', c.Select(v => N(v))) + "]" : N(radius.All);

    private static string LengthJson(Length? length) => length?.Raw switch
    {
        null => "null",
        string s => Str(s),
        var v => N(JsNumber.ToNumber(v)),
    };

    private string? RectAnim(Bar bar, BarRect rect, RectRadius radius)
    {
        if (!InBrowser(bar))
        {
            return null;
        }
        return Begin(bar, "rect", $"{bar.SeriesId}:{rect.OriginalDataIndex}", 400, 0)
            .Append(",\"g\":[").Append(N(rect.X)).Append(',').Append(N(rect.Y)).Append(',').Append(N(rect.Width)).Append(',').Append(N(rect.Height))
            .Append("],\"r\":").Append(Radius(radius))
            .Append(",\"b\":").Append(N(rect.StackedBarStart))
            .Append(",\"v\":").Append(Context.Layout == ChartLayout.Horizontal ? '0' : '1')
            .Append('}').ToString();
    }

    private string? LineAnim(Line line, IReadOnlyList<AreaPoint> points, ChartModel model)
    {
        if (!InBrowser(line))
        {
            return null;
        }
        return Begin(line, "line", line.SeriesId, 1500, 0)
            .Append(",\"p\":").Append(PointsJson(points.Select(p => (p.X, p.Y))))
            .Append(",\"c\":\"").Append(line.Type).Append('"')
            .Append(",\"l\":\"").Append(Context.Layout == ChartLayout.Vertical ? 'v' : 'h').Append('"')
            .Append(",\"n\":").Append(line.ConnectNulls ? "true" : "false")
            .Append(",\"a\":").Append(line.AnimateNewValues ? "true" : "false")
            .Append(",\"w\":").Append(N(model.Offset.Width)).Append(",\"h\":").Append(N(model.Offset.Height))
            .Append(",\"da\":").Append(Str(line.StrokeDasharray))
            .Append('}').ToString();
    }

    private string? AreaAnim(AreaGeometry geometry)
    {
        var area = geometry.Element;
        if (!InBrowser(area))
        {
            return null;
        }
        var baseLine = geometry.BaseLine is { } bl ? PointsJson(bl.Select(p => (p.X, p.Y))) : N(geometry.BaseLineValue ?? 0);
        return Begin(area, "area", area.SeriesId, 1500, 0)
            .Append(",\"p\":").Append(PointsJson(geometry.Points.Select(p => (p.X, p.Y))))
            .Append(",\"b\":").Append(baseLine)
            .Append(",\"c\":\"").Append(area.Type).Append('"')
            .Append(",\"l\":\"").Append(Context.Layout == ChartLayout.Vertical ? 'v' : 'h').Append('"')
            .Append(",\"n\":").Append(area.ConnectNulls ? "true" : "false")
            .Append(",\"r\":").Append(geometry.IsRange ? "true" : "false")
            .Append(",\"sw\":").Append(N(area.StrokeWidth ?? 1))
            .Append('}').ToString();
    }

    private string? PieAnim(PieBase pie, IReadOnlyList<SectorItem> sectors)
    {
        if (!InBrowser(pie))
        {
            return null;
        }
        var list = string.Join(',', sectors.Select((s, i) =>
            $"[{i},{N(s.Cx)},{N(s.Cy)},{N(s.InnerRadius)},{N(s.OuterRadius)},{N(s.StartAngle)},{N(s.EndAngle)},{N(s.PaddingAngle)}]"));
        return Begin(pie, "pie", pie.SeriesId, 1500, 400)
            .Append(",\"g\":[").Append(list).Append(']')
            .Append(",\"r\":").Append(LengthJson(pie.CornerRadius))
            .Append('}').ToString();
    }

    private string? SectorAnim(RadialBar radialBar, SectorItem sector, int index)
    {
        if (!InBrowser(radialBar))
        {
            return null;
        }
        return Begin(radialBar, "sector", $"{radialBar.SeriesId}:{index}", 1500, 0)
            .Append(",\"g\":[").Append(N(sector.Cx)).Append(',').Append(N(sector.Cy)).Append(',').Append(N(sector.InnerRadius)).Append(',')
            .Append(N(sector.OuterRadius)).Append(',').Append(N(sector.StartAngle)).Append(',').Append(N(sector.EndAngle)).Append(']')
            .Append(",\"r\":").Append(LengthJson(radialBar.CornerRadius))
            .Append(",\"f\":").Append(radialBar.ForceCornerRadius ? "true" : "false")
            .Append(",\"x\":").Append(radialBar.CornerIsExternal ? "true" : "false")
            .Append('}').ToString();
    }

    private string? RadarAnim(RadarGeometry geometry)
    {
        var radar = geometry.Element;
        if (!InBrowser(radar))
        {
            return null;
        }
        var points = "[" + string.Join(',', geometry.Points.Select(p => $"[{N(p.X)},{N(p.Y)},{N(p.Cx)},{N(p.Cy)}]")) + "]";
        var baseLine = geometry.IsRange
            ? "[" + string.Join(',', geometry.BaseLinePoints.Select(p => $"[{N(p.X)},{N(p.Y)},{N(p.Cx)},{N(p.Cy)}]")) + "]"
            : "null";
        return Begin(radar, "radar", radar.SeriesId, 1500, 0)
            .Append(",\"p\":").Append(points)
            .Append(",\"b\":").Append(baseLine)
            .Append(",\"n\":").Append(radar.ConnectNulls ? "true" : "false")
            .Append('}').ToString();
    }

    /// <summary>A dot that follows its series' points; radar dots enter from the centre.</summary>
    private string? DotAnim(SeriesBase series, int index, double cx, double cy, ChartPoint? origin)
    {
        if (!InBrowser(series))
        {
            return null;
        }
        var duration = series is Bar ? 400 : 1500;
        return Begin(series, "pt", $"{series.SeriesId}:{index}", duration, 0)
            .Append(",\"p\":[").Append(N(cx)).Append(',').Append(N(cy)).Append(']')
            .Append(",\"o\":").Append(origin is { } o ? $"[{N(o.X)},{N(o.Y)}]" : "null")
            .Append('}').ToString();
    }

    /// <summary>Labels charts.js hides while their series animates, as recharts does.</summary>
    private string? LabelHold(SeriesBase series) => InBrowser(series) ? series.SeriesId : null;
}
