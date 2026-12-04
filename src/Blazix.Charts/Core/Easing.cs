using System.Globalization;
using System.Text.RegularExpressions;

namespace Blazix.Charts.Core;

/// <summary>Animation easing from recharts (<c>configBezier</c>, <c>configSpring</c>) and <c>interpolate</c>.</summary>
internal static class Easing
{
    private const double Accuracy = 1e-4;

    public static Func<double, double> Bezier(AnimationEasing easing)
    {
        var (x1, y1, x2, y2) = easing switch
        {
            AnimationEasing.Linear => (0.0, 0.0, 1.0, 1.0),
            AnimationEasing.EaseIn => (0.42, 0.0, 1.0, 1.0),
            AnimationEasing.EaseOut => (0.42, 0.0, 0.58, 1.0),
            AnimationEasing.EaseInOut => (0.0, 0.0, 0.58, 1.0),
            _ => (0.25, 0.1, 0.25, 1.0),
        };
        return CreateBezier(x1, y1, x2, y2);
    }

    private static double[] Factor(double c1, double c2) => [0, 3 * c1, 3 * c2 - 6 * c1, 3 * c1 - 3 * c2 + 1];

    private static double Evaluate(double[] p, double t)
    {
        double sum = 0;
        for (var i = 0; i < p.Length; i++)
        {
            sum += p[i] * Math.Pow(t, i);
        }
        return sum;
    }

    private static Func<double, double> CreateBezier(double x1, double y1, double x2, double y2)
    {
        var px = Factor(x1, x2);
        var py = Factor(y1, y2);
        var dpx = new[] { px[1] * 1, px[2] * 2, px[3] * 3, 0 };
        return input =>
        {
            var t = input > 1 ? 1 : input;
            var x = t;
            for (var i = 0; i < 8; ++i)
            {
                var evalT = Evaluate(px, x) - t;
                var derVal = Evaluate(dpx, x);
                if (Math.Abs(evalT - t) < Accuracy || derVal < Accuracy)
                {
                    return Evaluate(py, x);
                }
                x = Math.Clamp(x - evalT / derVal, 0, 1);
            }
            return Evaluate(py, x);
        };
    }

    /// <summary>The spring stepper (stiffness 100, damping 8, 17 ms steps), run to completion as a t → progress table.</summary>
    public static (Func<double, double> Ease, double Duration) Spring()
    {
        const double stiff = 100, damping = 8, dt = 17;
        var values = new List<double> { 0 };
        double x = 0, v = 0;
        for (var guard = 0; guard < 2000; guard++)
        {
            var fSpring = -(x - 1) * stiff;
            var fDamping = v * damping;
            var newV = v + (fSpring - fDamping) * dt / 1000;
            var newX = v * dt / 1000 + x;
            if (Math.Abs(newX - 1) < Accuracy && Math.Abs(newV) < Accuracy)
            {
                values.Add(1);
                break;
            }
            x = newX;
            v = newV;
            values.Add(x);
        }
        var duration = (values.Count - 1) * dt;
        return (t =>
        {
            var position = Math.Clamp(t, 0, 1) * (values.Count - 1);
            var i = (int)Math.Floor(position);
            if (i >= values.Count - 1)
            {
                return 1;
            }
            var f = position - i;
            return values[i] + (values[i + 1] - values[i]) * f;
        }, duration);
    }

    /// <summary><c>interpolate</c> from recharts: rounds to four decimals.</summary>
    public static double Interpolate(double start, double end, double t) => JsNumber.Round4(start + t * (end - start));

    public static double? Interpolate(double? start, double? end, double t) =>
        start is { } s && end is { } e && !double.IsNaN(s) && !double.IsNaN(e) ? Interpolate(s, e, t) : end;
}

/// <summary><c>reduceCSSCalc</c> from recharts, for the <c>dy</c> of multi-line text.</summary>
internal static partial class CssCalc
{
    [GeneratedRegex(@"(-?\d+(?:\.\d+)?[a-zA-Z%]*)([*/])(-?\d+(?:\.\d+)?[a-zA-Z%]*)")]
    private static partial Regex MultiplyOrDivide();

    [GeneratedRegex(@"(-?\d+(?:\.\d+)?[a-zA-Z%]*)([+-])(-?\d+(?:\.\d+)?[a-zA-Z%]*)")]
    private static partial Regex AddOrSubtract();

    [GeneratedRegex("^(px|cm|vh|vw|em|rem|%|mm|in|pt|pc|ex|ch|vmin|vmax|Q)$")]
    private static partial Regex LengthUnit();

    [GeneratedRegex(@"(-?\d+(?:\.\d+)?)([a-zA-Z%]+)?")]
    private static partial Regex NumSplit();

    [GeneratedRegex(@".-\d+(?:\.\d+)?")]
    private static partial Regex HasSubtraction();

    [GeneratedRegex(@"\(([^()]*)\)")]
    private static partial Regex Parentheses();

    private readonly record struct Value(double Num, string Unit)
    {
        public static Value Make(double num, string unit)
        {
            if (double.IsNaN(num))
            {
                unit = "";
            }
            if (unit != "" && !LengthUnit().IsMatch(unit))
            {
                return new Value(double.NaN, "");
            }
            var rate = unit switch
            {
                "cm" => 96 / 2.54,
                "mm" => 96 / 25.4,
                "pt" => 96.0 / 72,
                "pc" => 96.0 / 6,
                "in" => 96.0,
                "Q" => 96 / (2.54 * 40),
                "px" => 1.0,
                _ => double.NaN,
            };
            return double.IsNaN(rate) ? new Value(num, unit) : new Value(num * rate, "px");
        }

        public static Value Parse(string s)
        {
            var match = NumSplit().Match(s);
            if (!match.Success)
            {
                return new Value(double.NaN, "");
            }
            return Make(double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), match.Groups[2].Success ? match.Groups[2].Value : "");
        }

        public override string ToString() => JsNumber.Format(Num) + Unit;
    }

    private static string Arithmetic(string expr)
    {
        if (expr.Contains("NaN", StringComparison.Ordinal))
        {
            return "NaN";
        }
        var newExpr = expr;
        while (newExpr.Contains('*', StringComparison.Ordinal) || newExpr.Contains('/', StringComparison.Ordinal))
        {
            var m = MultiplyOrDivide().Match(newExpr);
            if (!m.Success)
            {
                return "NaN";
            }
            var l = Value.Parse(m.Groups[1].Value);
            var r = Value.Parse(m.Groups[3].Value);
            if (l.Unit != "" && r.Unit != "" && l.Unit != r.Unit)
            {
                return "NaN";
            }
            var result = m.Groups[2].Value == "*"
                ? Value.Make(l.Num * r.Num, l.Unit != "" ? l.Unit : r.Unit)
                : Value.Make(l.Num / r.Num, l.Unit != "" ? l.Unit : r.Unit);
            if (double.IsNaN(result.Num))
            {
                return "NaN";
            }
            newExpr = MultiplyOrDivide().Replace(newExpr, result.ToString(), 1);
        }
        while (newExpr.Contains('+', StringComparison.Ordinal) || HasSubtraction().IsMatch(newExpr))
        {
            var m = AddOrSubtract().Match(newExpr);
            if (!m.Success)
            {
                return "NaN";
            }
            var l = Value.Parse(m.Groups[1].Value);
            var r = Value.Parse(m.Groups[3].Value);
            if (l.Unit != r.Unit)
            {
                return "NaN";
            }
            var result = m.Groups[2].Value == "+" ? Value.Make(l.Num + r.Num, l.Unit) : Value.Make(l.Num - r.Num, l.Unit);
            if (double.IsNaN(result.Num))
            {
                return "NaN";
            }
            newExpr = AddOrSubtract().Replace(newExpr, result.ToString(), 1);
        }
        return newExpr;
    }

    /// <summary>Evaluates <c>calc(...)</c>; empty when it can't.</summary>
    public static string Reduce(string expression)
    {
        try
        {
            var inner = expression[5..^1];
            var newExpr = string.Concat(inner.Where(c => !char.IsWhiteSpace(c)));
            var match = Parentheses().Match(newExpr);
            while (match.Success)
            {
                newExpr = Parentheses().Replace(newExpr, Arithmetic(match.Groups[1].Value), 1);
                match = Parentheses().Match(newExpr);
            }
            var result = Arithmetic(newExpr);
            return result == "NaN" ? "" : result;
        }
        catch (Exception e) when (e is FormatException or ArgumentException or OverflowException)
        {
            return "";
        }
    }
}
