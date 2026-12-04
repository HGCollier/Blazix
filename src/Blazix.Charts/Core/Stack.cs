namespace Blazix.Charts.Core;

/// <summary>d3-shape's <c>stack</c> with order none and the offsets recharts adds (<c>getStackedData</c>).</summary>
internal static class Stacker
{
    /// <summary>
    /// Stacks <paramref name="data"/> by each series' value; returns, per series, a [lower, upper] pair per data point.
    /// </summary>
    public static double[][][] Stack(IReadOnlyList<object?> data, IReadOnlyList<Func<object?, object?>> values, StackOffset offset)
    {
        var n = values.Count;
        var m = data.Count;
        var series = new double[n][][];
        for (var i = 0; i < n; i++)
        {
            series[i] = new double[m][];
            for (var j = 0; j < m; j++)
            {
                var raw = values[i](data[j]);
                series[i][j] = [0, raw is null ? 0 : JsNumber.ToNumber(raw is object?[] ? double.NaN : raw)];
            }
        }
        var order = Enumerable.Range(0, n).ToArray();
        switch (offset)
        {
            case StackOffset.Expand:
                Expand(series, order);
                break;
            case StackOffset.Silhouette:
                Silhouette(series, order);
                break;
            case StackOffset.Wiggle:
                Wiggle(series, order);
                break;
            case StackOffset.Sign:
                SignOffset(series);
                break;
            case StackOffset.Positive:
                Positive(series);
                break;
            default:
                None(series, order);
                break;
        }
        // A value that is itself a [low, high] range replaces the stacked pair (getStackedData in recharts).
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < m; j++)
            {
                if (values[i](data[j]) is { } v && DataAccess.AsRange(v) is { } range)
                {
                    series[i][j][0] = range.Low;
                    series[i][j][1] = range.High;
                }
            }
        }
        return series;
    }

    private static double Or0(double v) => double.IsNaN(v) ? 0 : v;

    private static void None(double[][][] series, int[] order)
    {
        var n = series.Length;
        if (!(n > 1))
        {
            return;
        }
        var s1 = series[order[0]];
        var m = s1.Length;
        for (var i = 1; i < n; ++i)
        {
            var s0 = s1;
            s1 = series[order[i]];
            for (var j = 0; j < m; ++j)
            {
                s1[j][0] = double.IsNaN(s0[j][1]) ? s0[j][0] : s0[j][1];
                s1[j][1] += s1[j][0];
            }
        }
    }

    private static void Expand(double[][][] series, int[] order)
    {
        var n = series.Length;
        if (!(n > 0))
        {
            return;
        }
        var m = series[0].Length;
        for (var j = 0; j < m; ++j)
        {
            double y = 0;
            for (var i = 0; i < n; ++i)
            {
                y += Or0(series[i][j][1]);
            }
            if (y != 0 && !double.IsNaN(y))
            {
                for (var i = 0; i < n; ++i)
                {
                    series[i][j][1] /= y;
                }
            }
        }
        None(series, order);
    }

    private static void Silhouette(double[][][] series, int[] order)
    {
        var n = series.Length;
        if (!(n > 0))
        {
            return;
        }
        var s0 = series[order[0]];
        var m = s0.Length;
        for (var j = 0; j < m; ++j)
        {
            double y = 0;
            for (var i = 0; i < n; ++i)
            {
                y += Or0(series[i][j][1]);
            }
            s0[j][0] = -y / 2;
            s0[j][1] += s0[j][0];
        }
        None(series, order);
    }

    private static void Wiggle(double[][][] series, int[] order)
    {
        var n = series.Length;
        if (!(n > 0))
        {
            return;
        }
        var s0 = series[order[0]];
        var m = s0.Length;
        if (!(m > 0))
        {
            return;
        }
        double y = 0;
        int j;
        for (j = 1; j < m; ++j)
        {
            double s1 = 0, s2 = 0;
            for (var i = 0; i < n; ++i)
            {
                var si = series[order[i]];
                var sij0 = Or0(si[j][1]);
                var sij1 = Or0(si[j - 1][1]);
                var s3 = (sij0 - sij1) / 2;
                for (var k = 0; k < i; ++k)
                {
                    var sk = series[order[k]];
                    s3 += Or0(sk[j][1]) - Or0(sk[j - 1][1]);
                }
                s1 += sij0;
                s2 += s3 * sij0;
            }
            s0[j - 1][0] = y;
            s0[j - 1][1] += y;
            if (s1 != 0 && !double.IsNaN(s1))
            {
                y -= s2 / s1;
            }
        }
        s0[j - 1][0] = y;
        s0[j - 1][1] += y;
        None(series, order);
    }

    private static void SignOffset(double[][][] series)
    {
        var n = series.Length;
        if (n <= 0)
        {
            return;
        }
        var m = series[0].Length;
        for (var j = 0; j < m; ++j)
        {
            double positive = 0, negative = 0;
            for (var i = 0; i < n; ++i)
            {
                var col = series[i][j];
                var value = double.IsNaN(col[1]) ? col[0] : col[1];
                if (value >= 0)
                {
                    col[0] = positive;
                    positive += value;
                    col[1] = positive;
                }
                else
                {
                    col[0] = negative;
                    negative += value;
                    col[1] = negative;
                }
            }
        }
    }

    private static void Positive(double[][][] series)
    {
        var n = series.Length;
        if (n <= 0)
        {
            return;
        }
        var m = series[0].Length;
        for (var j = 0; j < m; ++j)
        {
            double positive = 0;
            for (var i = 0; i < n; ++i)
            {
                var col = series[i][j];
                var value = double.IsNaN(col[1]) ? col[0] : col[1];
                if (value >= 0)
                {
                    col[0] = positive;
                    positive += value;
                    col[1] = positive;
                }
                else
                {
                    col[0] = 0;
                    col[1] = 0;
                }
            }
        }
    }
}
