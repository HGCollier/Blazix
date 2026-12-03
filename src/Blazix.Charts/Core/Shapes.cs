using System.Globalization;
using System.Text;

namespace Blazix.Charts.Core;

/// <summary>A point that may be missing (a null data value breaks a line).</summary>
internal readonly record struct NullablePoint(double? X, double? Y)
{
    public bool Defined => JsNumber.IsWellBehaved(X) && JsNumber.IsWellBehaved(Y);
}

/// <summary>recharts' shape paths: <c>Curve</c>'s <c>getPath</c>, <c>Rectangle</c>, <c>Sector</c>, <c>Polygon</c>, <c>Symbols</c>.</summary>
internal static class Shapes
{
    public const double Radian = Math.PI / 180;

    public static ChartPoint PolarToCartesian(double cx, double cy, double radius, double angle) =>
        new(cx + Math.Cos(-Radian * angle) * radius, cy + Math.Sin(-Radian * angle) * radius);

    /// <summary>
    /// recharts' <c>getPath</c>: a d3 line through the points, or a d3 area down to a number or to another line of points.
    /// </summary>
    public static string? CurvePath(
        CurveType type,
        IReadOnlyList<NullablePoint> points,
        ChartLayout? layout,
        bool connectNulls,
        double? baseLineValue = null,
        IReadOnlyList<NullablePoint>? baseLine = null)
    {
        var factory = Curves.Factory(type, layout);
        var path = new PathBuilder();
        var curve = factory(new PathContext(path));

        if (baseLine is not null)
        {
            var area = new List<(NullablePoint Point, NullablePoint? Base)>();
            for (var i = 0; i < points.Count; i++)
            {
                area.Add((points[i], i < baseLine.Count ? baseLine[i] : null));
            }
            static bool AreaDefined((NullablePoint Point, NullablePoint? Base) d) => d.Base is { Defined: true } && d.Point.Defined;
            if (connectNulls)
            {
                area = area.Where(AreaDefined).ToList();
            }
            var vertical = layout == ChartLayout.Vertical;
            DrawArea(curve, area.Count, i => AreaDefined(area[i]),
                i => vertical ? area[i].Base!.Value.X!.Value : area[i].Point.X!.Value,
                i => vertical ? area[i].Point.Y!.Value : area[i].Base!.Value.Y!.Value,
                i => vertical ? area[i].Point.X!.Value : null,
                i => vertical ? null : area[i].Point.Y!.Value);
            return path.IsEmpty ? null : path.ToString();
        }

        var format = connectNulls ? points.Where(p => p.Defined).ToList() : points;
        if (baseLineValue is { } b)
        {
            if (layout == ChartLayout.Vertical)
            {
                // shapeArea().y(getY).x1(getX).x0(baseLine)
                DrawArea(curve, format.Count, i => format[i].Defined, _ => b, i => format[i].Y!.Value, i => format[i].X!.Value, null);
            }
            else
            {
                // shapeArea().x(getX).y1(getY).y0(baseLine)
                DrawArea(curve, format.Count, i => format[i].Defined, i => format[i].X!.Value, _ => b, null, i => format[i].Y!.Value);
            }
            return path.IsEmpty ? null : path.ToString();
        }

        DrawLine(curve, format.Count, i => format[i].Defined, i => format[i].X!.Value, i => format[i].Y!.Value);
        return path.IsEmpty ? null : path.ToString();
    }

    /// <summary>d3's <c>line()</c>.</summary>
    private static void DrawLine(ICurve output, int n, Func<int, bool> defined, Func<int, double> x, Func<int, double> y)
    {
        var defined0 = false;
        for (var i = 0; i <= n; ++i)
        {
            var isDefined = i < n && defined(i);
            if (isDefined != defined0)
            {
                defined0 = !defined0;
                if (defined0)
                {
                    output.LineStart();
                }
                else
                {
                    output.LineEnd();
                }
            }
            if (defined0)
            {
                output.Point(x(i), y(i));
            }
        }
    }

    /// <summary>d3's <c>area()</c>: x0/y0 are the base line, x1/y1 (when given) the top line.</summary>
    private static void DrawArea(
        ICurve output, int n, Func<int, bool> defined,
        Func<int, double> x0, Func<int, double> y0, Func<int, double?>? x1, Func<int, double?>? y1)
    {
        var x0z = new double[n];
        var y0z = new double[n];
        var defined0 = false;
        var j = 0;
        for (var i = 0; i <= n; ++i)
        {
            var isDefined = i < n && defined(i);
            if (isDefined != defined0)
            {
                defined0 = !defined0;
                if (defined0)
                {
                    j = i;
                    output.AreaStart();
                    output.LineStart();
                }
                else
                {
                    output.LineEnd();
                    output.LineStart();
                    for (var k = i - 1; k >= j; --k)
                    {
                        output.Point(x0z[k], y0z[k]);
                    }
                    output.LineEnd();
                    output.AreaEnd();
                }
            }
            if (defined0)
            {
                x0z[i] = x0(i);
                y0z[i] = y0(i);
                output.Point(x1?.Invoke(i) ?? x0z[i], y1?.Invoke(i) ?? y0z[i]);
            }
        }
    }

    /// <summary>recharts' <c>getRectanglePath</c>, with a radius for every corner or one for all.</summary>
    public static string RectanglePath(double x, double y, double width, double height, double[]? radii, double radius)
    {
        var roundedWidth = JsNumber.Round4(width);
        var roundedHeight = JsNumber.Round4(height);
        var maxRadius = Math.Min(Math.Abs(roundedWidth) / 2, Math.Abs(roundedHeight) / 2);
        var ySign = roundedHeight >= 0 ? 1 : -1;
        var xSign = roundedWidth >= 0 ? 1 : -1;
        var clockWise = (roundedHeight >= 0 && roundedWidth >= 0) || (roundedHeight < 0 && roundedWidth < 0) ? 1 : 0;
        static string R(double v) => JsNumber.R4(v);
        var sb = new StringBuilder();
        if (maxRadius > 0 && radii is not null)
        {
            var r = new double[4];
            for (var i = 0; i < 4; i++)
            {
                var value = i < radii.Length ? radii[i] : 0;
                r[i] = value > maxRadius ? maxRadius : value;
            }
            sb.Append("M").Append(R(x)).Append(',').Append(R(y + ySign * r[0]));
            if (r[0] > 0)
            {
                sb.Append("A ").Append(R(r[0])).Append(',').Append(R(r[0])).Append(",0,0,").Append(clockWise).Append(',')
                    .Append(R(x + xSign * r[0])).Append(',').Append(R(y));
            }
            sb.Append("L ").Append(R(x + width - xSign * r[1])).Append(',').Append(R(y));
            if (r[1] > 0)
            {
                sb.Append("A ").Append(R(r[1])).Append(',').Append(R(r[1])).Append(",0,0,").Append(clockWise).Append(", ")
                    .Append(R(x + width)).Append(',').Append(R(y + ySign * r[1]));
            }
            sb.Append("L ").Append(R(x + width)).Append(',').Append(R(y + height - ySign * r[2]));
            if (r[2] > 0)
            {
                sb.Append("A ").Append(R(r[2])).Append(',').Append(R(r[2])).Append(",0,0,").Append(clockWise).Append(", ")
                    .Append(R(x + width - xSign * r[2])).Append(',').Append(R(y + height));
            }
            sb.Append("L ").Append(R(x + xSign * r[3])).Append(',').Append(R(y + height));
            if (r[3] > 0)
            {
                sb.Append("A ").Append(R(r[3])).Append(',').Append(R(r[3])).Append(",0,0,").Append(clockWise).Append(", ")
                    .Append(R(x)).Append(',').Append(R(y + height - ySign * r[3]));
            }
            sb.Append('Z');
        }
        else if (maxRadius > 0 && radius > 0)
        {
            var nr = Math.Min(maxRadius, radius);
            var a = $"A {R(nr)},{R(nr)},0,0,{clockWise},";
            sb.Append("M ").Append(R(x)).Append(',').Append(R(y + ySign * nr))
                .Append(' ').Append(a).Append(R(x + xSign * nr)).Append(',').Append(R(y))
                .Append(" L ").Append(R(x + width - xSign * nr)).Append(',').Append(R(y))
                .Append(' ').Append(a).Append(R(x + width)).Append(',').Append(R(y + ySign * nr))
                .Append(" L ").Append(R(x + width)).Append(',').Append(R(y + height - ySign * nr))
                .Append(' ').Append(a).Append(R(x + width - xSign * nr)).Append(',').Append(R(y + height))
                .Append(" L ").Append(R(x + xSign * nr)).Append(',').Append(R(y + height))
                .Append(' ').Append(a).Append(R(x)).Append(',').Append(R(y + height - ySign * nr)).Append(" Z");
        }
        else
        {
            sb.Append("M ").Append(R(x)).Append(',').Append(R(y)).Append(" h ").Append(R(width)).Append(" v ")
                .Append(R(height)).Append(" h ").Append(R(-width)).Append(" Z");
        }
        return sb.ToString();
    }

    private static double SectorDeltaAngle(double startAngle, double endAngle)
    {
        var sign = JsNumber.Sign(endAngle - startAngle);
        var deltaAngle = Math.Min(Math.Abs(endAngle - startAngle), 359.999);
        return sign * deltaAngle;
    }

    /// <summary>recharts' <c>Sector</c> path, with or without rounded corners.</summary>
    public static string? SectorPath(
        double cx, double cy, double innerRadius, double outerRadius, double startAngle, double endAngle,
        object? cornerRadius, bool forceCornerRadius, bool cornerIsExternal)
    {
        if (outerRadius < innerRadius || startAngle == endAngle)
        {
            return null;
        }
        var deltaRadius = outerRadius - innerRadius;
        var cr = JsNumber.GetPercentValue(cornerRadius, deltaRadius, 0, true);
        if (cr > 0 && Math.Abs(startAngle - endAngle) < 360)
        {
            return SectorWithCorner(cx, cy, innerRadius, outerRadius, Math.Min(cr, deltaRadius / 2), forceCornerRadius,
                cornerIsExternal, startAngle, endAngle);
        }
        return PlainSectorPath(cx, cy, innerRadius, outerRadius, startAngle, endAngle);
    }

    private static string P(ChartPoint p) => $"{JsNumber.R4(p.X)},{JsNumber.R4(p.Y)}";
    private static string N(double v) => JsNumber.R4(v);

    private static string PlainSectorPath(double cx, double cy, double innerRadius, double outerRadius, double startAngle, double endAngle)
    {
        var angle = SectorDeltaAngle(startAngle, endAngle);
        var tempEndAngle = startAngle + angle;
        var outerStart = PolarToCartesian(cx, cy, outerRadius, startAngle);
        var outerEnd = PolarToCartesian(cx, cy, outerRadius, tempEndAngle);
        var large = Math.Abs(angle) > 180 ? 1 : 0;
        var path = $"M {P(outerStart)} A {N(outerRadius)},{N(outerRadius)},0,{large},{(startAngle > tempEndAngle ? 1 : 0)},{P(outerEnd)} ";
        if (innerRadius > 0)
        {
            var innerStart = PolarToCartesian(cx, cy, innerRadius, startAngle);
            var innerEnd = PolarToCartesian(cx, cy, innerRadius, tempEndAngle);
            path += $"L {P(innerEnd)} A {N(innerRadius)},{N(innerRadius)},0,{large},{(startAngle <= tempEndAngle ? 1 : 0)},{P(innerStart)} Z";
        }
        else
        {
            path += $"L {N(cx)},{N(cy)} Z";
        }
        return path;
    }

    private static (ChartPoint Center, ChartPoint CircleTangency, ChartPoint LineTangency, double Theta) TangentCircle(
        double cx, double cy, double radius, double angle, int sign, bool isExternal, double cornerRadius, bool cornerIsExternal)
    {
        var centerRadius = cornerRadius * (isExternal ? 1 : -1) + radius;
        var theta = Math.Asin(cornerRadius / centerRadius) / Radian;
        var centerAngle = cornerIsExternal ? angle : angle + sign * theta;
        var center = PolarToCartesian(cx, cy, centerRadius, centerAngle);
        var circleTangency = PolarToCartesian(cx, cy, radius, centerAngle);
        var lineTangencyAngle = cornerIsExternal ? angle - sign * theta : angle;
        var lineTangency = PolarToCartesian(cx, cy, centerRadius * Math.Cos(theta * Radian), lineTangencyAngle);
        return (center, circleTangency, lineTangency, theta);
    }

    private static string SectorWithCorner(
        double cx, double cy, double innerRadius, double outerRadius, double cornerRadius, bool forceCornerRadius,
        bool cornerIsExternal, double startAngle, double endAngle)
    {
        var sign = JsNumber.Sign(endAngle - startAngle);
        var (_, soct, solt, sot) = TangentCircle(cx, cy, outerRadius, startAngle, sign, false, cornerRadius, cornerIsExternal);
        var (_, eoct, eolt, eot) = TangentCircle(cx, cy, outerRadius, endAngle, -sign, false, cornerRadius, cornerIsExternal);
        var outerArcAngle = cornerIsExternal ? Math.Abs(startAngle - endAngle) : Math.Abs(startAngle - endAngle) - sot - eot;
        if (outerArcAngle < 0)
        {
            if (forceCornerRadius)
            {
                return $"M {P(solt)} a{N(cornerRadius)},{N(cornerRadius)},0,0,1,{N(cornerRadius * 2)},0 a{N(cornerRadius)},{N(cornerRadius)},0,0,1,{N(-cornerRadius * 2)},0 ";
            }
            return PlainSectorPath(cx, cy, innerRadius, outerRadius, startAngle, endAngle);
        }
        var sweep = sign < 0 ? 1 : 0;
        var path = $"M {P(solt)} A{N(cornerRadius)},{N(cornerRadius)},0,0,{sweep},{P(soct)} A{N(outerRadius)},{N(outerRadius)},0,{(outerArcAngle > 180 ? 1 : 0)},{sweep},{P(eoct)} A{N(cornerRadius)},{N(cornerRadius)},0,0,{sweep},{P(eolt)} ";
        if (innerRadius > 0)
        {
            var (_, sict, silt, sit) = TangentCircle(cx, cy, innerRadius, startAngle, sign, true, cornerRadius, cornerIsExternal);
            var (_, eict, eilt, eit) = TangentCircle(cx, cy, innerRadius, endAngle, -sign, true, cornerRadius, cornerIsExternal);
            var innerArcAngle = cornerIsExternal ? Math.Abs(startAngle - endAngle) : Math.Abs(startAngle - endAngle) - sit - eit;
            if (innerArcAngle < 0 && cornerRadius == 0)
            {
                return $"{path}L{JsNumber.Format(cx)},{JsNumber.Format(cy)}Z";
            }
            path += $"L{P(eilt)} A{N(cornerRadius)},{N(cornerRadius)},0,0,{sweep},{P(eict)} A{N(innerRadius)},{N(innerRadius)},0,{(innerArcAngle > 180 ? 1 : 0)},{(sign > 0 ? 1 : 0)},{P(sict)} A{N(cornerRadius)},{N(cornerRadius)},0,0,{sweep},{P(silt)}Z";
        }
        else
        {
            path += $"L{N(cx)},{N(cy)}Z";
        }
        return path;
    }

    private static List<List<ChartPoint>> ParsedPolygonPoints(IReadOnlyList<NullablePoint> points)
    {
        var segments = new List<List<ChartPoint>> { new() };
        foreach (var entry in points)
        {
            var last = segments[^1];
            if (entry.Defined)
            {
                last.Add(new ChartPoint(entry.X!.Value, entry.Y!.Value));
            }
            else if (last.Count > 0)
            {
                segments.Add([]);
            }
        }
        if (points.Count > 0 && points[0].Defined)
        {
            segments[^1].Add(new ChartPoint(points[0].X!.Value, points[0].Y!.Value));
        }
        if (segments[^1].Count <= 0)
        {
            segments.RemoveAt(segments.Count - 1);
        }
        return segments;
    }

    /// <summary>recharts' <c>getSinglePolygonPath</c>.</summary>
    public static string PolygonPath(IReadOnlyList<NullablePoint> points, bool connectNulls)
    {
        var segments = ParsedPolygonPoints(points);
        if (connectNulls)
        {
            segments = [segments.SelectMany(s => s).ToList()];
        }
        var sb = new StringBuilder();
        foreach (var segment in segments)
        {
            for (var i = 0; i < segment.Count; i++)
            {
                sb.Append(i == 0 ? 'M' : 'L').Append(N(segment[i].X)).Append(',').Append(N(segment[i].Y));
            }
        }
        if (segments.Count == 1)
        {
            sb.Append('Z');
        }
        return sb.ToString();
    }

    /// <summary>recharts' <c>getRanglePath</c>: the outer polygon, then back along the base line.</summary>
    public static string RangePolygonPath(IReadOnlyList<NullablePoint> points, IReadOnlyList<NullablePoint> baseLinePoints, bool connectNulls)
    {
        var outer = PolygonPath(points, connectNulls);
        var reversed = baseLinePoints.Reverse().ToList();
        var inner = PolygonPath(reversed, connectNulls);
        return $"{(outer.EndsWith('Z') ? outer[..^1] : outer)}L{(inner.Length > 0 ? inner[1..] : inner)}";
    }

    /// <summary>The polar grid's ring path through the given angles.</summary>
    public static string PolarPolygonPath(double radius, double cx, double cy, IReadOnlyList<double> angles)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < angles.Count; i++)
        {
            var point = PolarToCartesian(cx, cy, radius, angles[i]);
            sb.Append(i == 0 ? "M " : "L ").Append(JsNumber.Format(point.X)).Append(',').Append(JsNumber.Format(point.Y));
        }
        sb.Append('Z');
        return sb.ToString();
    }

    /// <summary>recharts' <c>Symbols</c> path, centred on 0,0. <paramref name="sizeIsDiameter"/> is <c>sizeType="diameter"</c>.</summary>
    public static string? SymbolPath(LegendType type, double size, bool sizeIsDiameter)
    {
        var area = sizeIsDiameter ? SymbolArea(size, type) : size;
        var path = new PathBuilder();
        switch (type)
        {
            case LegendType.Cross:
            {
                var r = Math.Sqrt(area / 5) / 2;
                path.MoveTo(-3 * r, -r);
                path.LineTo(-r, -r);
                path.LineTo(-r, -3 * r);
                path.LineTo(r, -3 * r);
                path.LineTo(r, -r);
                path.LineTo(3 * r, -r);
                path.LineTo(3 * r, r);
                path.LineTo(r, r);
                path.LineTo(r, 3 * r);
                path.LineTo(-r, 3 * r);
                path.LineTo(-r, r);
                path.LineTo(-3 * r, r);
                path.ClosePath();
                break;
            }
            case LegendType.Diamond:
            {
                var tan30 = Math.Sqrt(1.0 / 3);
                var y = Math.Sqrt(area / (tan30 * 2));
                var x = y * tan30;
                path.MoveTo(0, -y);
                path.LineTo(x, 0);
                path.LineTo(0, y);
                path.LineTo(-x, 0);
                path.ClosePath();
                break;
            }
            case LegendType.Square:
            {
                var w = Math.Sqrt(area);
                var x = -w / 2;
                path.Rect(x, x, w, w);
                break;
            }
            case LegendType.Star:
            {
                const double ka = 0.89081309152928522810;
                var kr = Math.Sin(Math.PI / 10) / Math.Sin(7 * Math.PI / 10);
                var kx = Math.Sin(2 * Math.PI / 10) * kr;
                var ky = -Math.Cos(2 * Math.PI / 10) * kr;
                var r = Math.Sqrt(area * ka);
                var x = kx * r;
                var y = ky * r;
                path.MoveTo(0, -r);
                path.LineTo(x, y);
                for (var i = 1; i < 5; ++i)
                {
                    var a = 2 * Math.PI * i / 5;
                    var c = Math.Cos(a);
                    var s = Math.Sin(a);
                    path.LineTo(s * r, -c * r);
                    path.LineTo(c * x - s * y, s * x + c * y);
                }
                path.ClosePath();
                break;
            }
            case LegendType.Triangle:
            {
                var sqrt3 = Math.Sqrt(3);
                var y = -Math.Sqrt(area / (sqrt3 * 3));
                path.MoveTo(0, y * 2);
                path.LineTo(-sqrt3 * y, -y);
                path.LineTo(sqrt3 * y, -y);
                path.ClosePath();
                break;
            }
            case LegendType.Wye:
            {
                const double c = -0.5;
                var s = Math.Sqrt(3) / 2;
                var k = 1 / Math.Sqrt(12);
                var a = (k / 2 + 1) * 3;
                var r = Math.Sqrt(area / a);
                double x0 = r / 2, y0 = r * k;
                double x1 = x0, y1 = r * k + r;
                double x2 = -x1, y2 = y1;
                path.MoveTo(x0, y0);
                path.LineTo(x1, y1);
                path.LineTo(x2, y2);
                path.LineTo(c * x0 - s * y0, s * x0 + c * y0);
                path.LineTo(c * x1 - s * y1, s * x1 + c * y1);
                path.LineTo(c * x2 - s * y2, s * x2 + c * y2);
                path.LineTo(c * x0 + s * y0, c * y0 - s * x0);
                path.LineTo(c * x1 + s * y1, c * y1 - s * x1);
                path.LineTo(c * x2 + s * y2, c * y2 - s * x2);
                path.ClosePath();
                break;
            }
            default:
            {
                var r = Math.Sqrt(area / Math.PI);
                path.MoveTo(r, 0);
                path.Arc(0, 0, r, 0, 2 * Math.PI);
                break;
            }
        }
        return path.IsEmpty ? null : path.ToString();
    }

    private static double SymbolArea(double size, LegendType type) => type switch
    {
        LegendType.Cross => 5 * size * size / 9,
        LegendType.Diamond => 0.5 * size * size / Math.Sqrt(3),
        LegendType.Square => size * size,
        LegendType.Star => 1.25 * size * size * (Math.Tan(18 * Radian) - Math.Tan(36 * Radian) * Math.Pow(Math.Tan(18 * Radian), 2)),
        LegendType.Triangle => Math.Sqrt(3) * size * size / 4,
        LegendType.Wye => (21 - 10 * Math.Sqrt(3)) * size * size / 8,
        _ => Math.PI * size * size / 4,
    };

    /// <summary>
    /// The length of an SVG path made of M, L, C, Z (and A, approximated by its chord), which is what the line
    /// animation's <c>stroke-dasharray</c> needs. recharts reads it from the DOM with <c>getTotalLength()</c>.
    /// </summary>
    public static double PathLength(string? d)
    {
        if (string.IsNullOrEmpty(d))
        {
            return 0;
        }
        var tokens = Tokenize(d);
        double length = 0, x = 0, y = 0, sx = 0, sy = 0;
        var i = 0;
        char command = 'M';
        while (i < tokens.Count)
        {
            if (tokens[i] is string s)
            {
                command = s[0];
                i++;
                if (command is 'Z' or 'z')
                {
                    length += Math.Sqrt((sx - x) * (sx - x) + (sy - y) * (sy - y));
                    x = sx;
                    y = sy;
                }
                continue;
            }
            double Next() => tokens[i++] is double v ? v : 0;
            switch (command)
            {
                case 'M':
                    x = sx = Next();
                    y = sy = Next();
                    command = 'L';
                    break;
                case 'L':
                {
                    var nx = Next();
                    var ny = Next();
                    length += Math.Sqrt((nx - x) * (nx - x) + (ny - y) * (ny - y));
                    x = nx;
                    y = ny;
                    break;
                }
                case 'C':
                {
                    double x1 = Next(), y1 = Next(), x2 = Next(), y2 = Next(), ex = Next(), ey = Next();
                    length += BezierLength(x, y, x1, y1, x2, y2, ex, ey);
                    x = ex;
                    y = ey;
                    break;
                }
                case 'A':
                {
                    Next();
                    Next();
                    Next();
                    Next();
                    Next();
                    var nx = Next();
                    var ny = Next();
                    length += Math.Sqrt((nx - x) * (nx - x) + (ny - y) * (ny - y));
                    x = nx;
                    y = ny;
                    break;
                }
                default:
                    i++;
                    break;
            }
        }
        return length;
    }

    private static double BezierLength(double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3)
    {
        const int steps = 32;
        double length = 0, px = x0, py = y0;
        for (var k = 1; k <= steps; k++)
        {
            var t = (double)k / steps;
            var mt = 1 - t;
            var bx = mt * mt * mt * x0 + 3 * mt * mt * t * x1 + 3 * mt * t * t * x2 + t * t * t * x3;
            var by = mt * mt * mt * y0 + 3 * mt * mt * t * y1 + 3 * mt * t * t * y2 + t * t * t * y3;
            length += Math.Sqrt((bx - px) * (bx - px) + (by - py) * (by - py));
            px = bx;
            py = by;
        }
        return length;
    }

    private static List<object> Tokenize(string d)
    {
        var tokens = new List<object>();
        var i = 0;
        while (i < d.Length)
        {
            var c = d[i];
            if (char.IsLetter(c) && c is not 'e' and not 'E')
            {
                tokens.Add(c.ToString());
                i++;
            }
            else if (c is '-' or '+' or '.' || char.IsDigit(c))
            {
                var start = i;
                i++;
                while (i < d.Length && (char.IsDigit(d[i]) || d[i] == '.' || d[i] is 'e' or 'E'
                    || (d[i] is '-' or '+' && d[i - 1] is 'e' or 'E')))
                {
                    i++;
                }
                if (double.TryParse(d.AsSpan(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                {
                    tokens.Add(v);
                }
            }
            else
            {
                i++;
            }
        }
        return tokens;
    }
}
