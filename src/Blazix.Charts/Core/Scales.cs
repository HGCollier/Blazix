using System.Globalization;

namespace Blazix.Charts.Core;

/// <summary>
/// recharts' <c>RechartsScale</c>: a d3 scale (linear, band or point) with the range sorted, plus <c>map</c> that can
/// place a value at the start, middle or end of its band.
/// </summary>
internal abstract class Scale
{
    /// <summary>The domain as the scale holds it (numbers for linear, distinct values for band and point).</summary>
    public abstract IReadOnlyList<object?> Domain { get; }

    /// <summary>The range as configured (may run backwards).</summary>
    public abstract (double R0, double R1) RawRange { get; }

    public double RangeMin => Math.Min(RawRange.R0, RawRange.R1);
    public double RangeMax => Math.Max(RawRange.R0, RawRange.R1);

    /// <summary>The band's width, for band and point scales; null for continuous ones.</summary>
    public virtual double? Bandwidth => null;

    /// <summary>Tick values, for continuous scales; null otherwise.</summary>
    public virtual IReadOnlyList<double>? Ticks(int? count) => null;

    public abstract double? MapRaw(object? value);

    public double? Map(object? value, BandPosition position = BandPosition.Start)
    {
        var baseValue = MapRaw(value);
        if (baseValue is not { } v)
        {
            return null;
        }
        if (Bandwidth is { } bandwidth)
        {
            switch (position)
            {
                case BandPosition.Middle:
                    v += bandwidth / 2;
                    break;
                case BandPosition.End:
                    v += bandwidth;
                    break;
            }
        }
        return v;
    }

    public bool IsInRange(double value)
    {
        var first = RangeMin;
        var last = RangeMax;
        return first <= last ? value >= first && value <= last : value >= last && value <= first;
    }
}

internal enum BandPosition
{
    Start,
    Middle,
    End,
}

/// <summary>d3's <c>scaleLinear</c> (no clamping, no nice), with <c>ticks</c> from d3-array.</summary>
internal sealed class LinearScale : Scale
{
    private readonly double[] _domain;
    private readonly double _r0, _r1;

    public LinearScale(IEnumerable<object?> domain, double r0, double r1)
    {
        _domain = domain.Select(JsNumber.ToNumber).ToArray();
        if (_domain.Length == 0)
        {
            _domain = [0, 1];
        }
        _r0 = r0;
        _r1 = r1;
    }

    private object?[]? _boxedDomain;

    public override IReadOnlyList<object?> Domain => _boxedDomain ??= _domain.Cast<object?>().ToArray();
    public IReadOnlyList<double> NumericDomain => _domain;
    public override (double R0, double R1) RawRange => (_r0, _r1);

    public override IReadOnlyList<double> Ticks(int? count) =>
        D3Ticks.Ticks(_domain[0], _domain[^1], count ?? 10);

    public override double? MapRaw(object? value)
    {
        if (value is null)
        {
            return null;
        }
        var x = JsNumber.ToNumber(value);
        if (double.IsNaN(x))
        {
            return null;
        }
        return MapNumber(x);
    }

    public double MapNumber(double x)
    {
        if (_domain.Length > 2)
        {
            return PolyMap(x);
        }
        double d0 = _domain[0], d1 = _domain[^1], r0 = _r0, r1 = _r1;
        if (d1 < d0)
        {
            (d0, d1) = (d1, d0);
            (r0, r1) = (r1, r0);
        }
        var t = Normalize(d0, d1, x);
        return r0 * (1 - t) + r1 * t;
    }

    private static double Normalize(double a, double b, double x)
    {
        var span = b - a;
        if (span != 0 && !double.IsNaN(span))
        {
            return (x - a) / span;
        }
        return double.IsNaN(span) ? double.NaN : 0.5;
    }

    private double PolyMap(double x)
    {
        // d3's polymap: piecewise between consecutive domain values, with the range spread across them.
        var domain = _domain;
        var range = new[] { _r0, _r1 };
        var j = Math.Min(domain.Length, range.Length) - 1;
        if (j < 1)
        {
            return _r0;
        }
        var i = 0;
        while (i < j - 1 && x >= domain[i + 1])
        {
            i++;
        }
        var t = Normalize(domain[i], domain[i + 1], x);
        return range[i] * (1 - t) + range[i + 1] * t;
    }
}

/// <summary>d3's <c>scaleBand</c>; <see cref="IsPoint"/> makes it <c>scalePoint</c> (padding inner 1).</summary>
internal sealed class BandScale : Scale
{
    private readonly List<object?> _domain = [];
    private readonly Dictionary<object, int> _index = new(DomainKeyComparer.Instance);
    private readonly double[] _values;
    private readonly double _r0, _r1;
    private readonly double _bandwidth;

    public BandScale(IEnumerable<object?> domain, double r0, double r1, bool isPoint)
    {
        IsPoint = isPoint;
        foreach (var value in domain)
        {
            var key = DomainKeyComparer.Key(value);
            if (!_index.ContainsKey(key))
            {
                _index[key] = _domain.Count;
                _domain.Add(value);
            }
        }
        _r0 = r0;
        _r1 = r1;

        double paddingInner = isPoint ? 1 : 0;
        double paddingOuter = 0;
        const double align = 0.5;
        var n = _domain.Count;
        var reverse = r1 < r0;
        var start = reverse ? r1 : r0;
        var stop = reverse ? r0 : r1;
        var step = (stop - start) / Math.Max(1, n - paddingInner + paddingOuter * 2);
        start += (stop - start - step * (n - paddingInner)) * align;
        _bandwidth = step * (1 - paddingInner);
        Step = step;
        _values = new double[n];
        for (var i = 0; i < n; i++)
        {
            _values[i] = start + step * i;
        }
        if (reverse)
        {
            Array.Reverse(_values);
        }
    }

    public bool IsPoint { get; }
    public double Step { get; }
    public override IReadOnlyList<object?> Domain => _domain;
    public override (double R0, double R1) RawRange => (_r0, _r1);
    public override double? Bandwidth => _bandwidth;

    public override double? MapRaw(object? value)
    {
        if (_index.TryGetValue(DomainKeyComparer.Key(value), out var i) && i < _values.Length)
        {
            return _values[i];
        }
        return null;
    }
}

/// <summary>
/// Keys values the way d3's <c>InternMap</c> does: by their primitive value, so <c>1</c> (int) and <c>1.0</c> (double)
/// are the same category, as they are in JavaScript.
/// </summary>
internal sealed class DomainKeyComparer : IEqualityComparer<object>
{
    public static readonly DomainKeyComparer Instance = new();
    private static readonly object NullKey = new();

    public static object Key(object? value)
    {
        if (value is null)
        {
            return NullKey;
        }
        if (JsNumber.IsNumeric(value) || value is DateTime or DateTimeOffset or DateOnly)
        {
            return JsNumber.ToNumber(value);
        }
        return value;
    }

    public new bool Equals(object? x, object? y) => object.Equals(x, y);
    public int GetHashCode(object obj) => obj.GetHashCode();
}

/// <summary>d3-array's <c>ticks</c>.</summary>
internal static class D3Ticks
{
    private static readonly double E10 = Math.Sqrt(50);
    private static readonly double E5 = Math.Sqrt(10);
    private static readonly double E2 = Math.Sqrt(2);

    private static (double I1, double I2, double Inc) TickSpec(double start, double stop, double count)
    {
        var step = (stop - start) / Math.Max(0, count);
        var power = Math.Floor(Math.Log10(step));
        var error = step / Math.Pow(10, power);
        var factor = error >= E10 ? 10 : error >= E5 ? 5 : error >= E2 ? 2 : 1;
        double i1, i2, inc;
        if (power < 0)
        {
            inc = Math.Pow(10, -power) / factor;
            i1 = JsNumber.Round(start * inc);
            i2 = JsNumber.Round(stop * inc);
            if (i1 / inc < start)
            {
                ++i1;
            }
            if (i2 / inc > stop)
            {
                --i2;
            }
            inc = -inc;
        }
        else
        {
            inc = Math.Pow(10, power) * factor;
            i1 = JsNumber.Round(start / inc);
            i2 = JsNumber.Round(stop / inc);
            if (i1 * inc < start)
            {
                ++i1;
            }
            if (i2 * inc > stop)
            {
                --i2;
            }
        }
        if (i2 < i1 && 0.5 <= count && count < 2)
        {
            return TickSpec(start, stop, count * 2);
        }
        return (i1, i2, inc);
    }

    public static IReadOnlyList<double> Ticks(double start, double stop, double count)
    {
        if (!(count > 0))
        {
            return [];
        }
        if (start == stop)
        {
            return [start];
        }
        var reverse = stop < start;
#pragma warning disable S2234 // d3 swaps the ends for a reversed domain.
        var (i1, i2, inc) = reverse ? TickSpec(stop, start, count) : TickSpec(start, stop, count);
#pragma warning restore S2234
        if (!(i2 >= i1))
        {
            return [];
        }
        var n = (int)(i2 - i1 + 1);
        var ticks = new double[n];
        if (reverse)
        {
            for (var i = 0; i < n; ++i)
            {
                ticks[i] = inc < 0 ? (i2 - i) / -inc : (i2 - i) * inc;
            }
        }
        else
        {
            for (var i = 0; i < n; ++i)
            {
                ticks[i] = inc < 0 ? (i1 + i) / -inc : (i1 + i) * inc;
            }
        }
        return ticks;
    }
}

/// <summary>recharts' <c>getNiceTickValues</c> and <c>getTickValuesFixedDomain</c>, in decimal arithmetic.</summary>
internal static class NiceTickValues
{
    private static decimal Dec(double value)
    {
        try
        {
            return decimal.Parse(JsNumber.Format(value), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is OverflowException or FormatException)
        {
            return (decimal)value;
        }
    }

    private static double Num(decimal value) =>
        double.Parse(value.ToString(CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);

    private static decimal Pow10(int exponent)
    {
        var result = 1m;
        if (exponent >= 0)
        {
            for (var i = 0; i < exponent; i++)
            {
                result *= 10m;
            }
        }
        else
        {
            for (var i = 0; i < -exponent; i++)
            {
                result /= 10m;
            }
        }
        return result;
    }

    private static int DigitCount(double value) =>
        value == 0 ? 1 : (int)Math.Floor(Math.Log10(Math.Abs(value))) + 1;

    private static decimal AdaptiveStep(decimal roughStep, bool allowDecimals, int correctionFactor)
    {
        if (roughStep <= 0)
        {
            return 0;
        }
        var digitCount = DigitCount(Num(roughStep));
        var digitCountValue = Pow10(digitCount);
        var stepRatio = roughStep / digitCountValue;
        var stepRatioScale = digitCount != 1 ? 0.05m : 0.1m;
        var amendStepRatio = (Dec(Math.Ceiling(Num(stepRatio / stepRatioScale))) + correctionFactor) * stepRatioScale;
        var formatStep = amendStepRatio * digitCountValue;
        return allowDecimals ? Dec(Num(formatStep)) : Dec(Math.Ceiling(Num(formatStep)));
    }

    private static readonly double[] NiceSteps = [1, 2, 2.5, 5];

    private static decimal Snap125Step(decimal roughStep, bool allowDecimals, int correctionFactor)
    {
        if (roughStep <= 0)
        {
            return 0;
        }
        var roughNum = Num(roughStep);
        var exponent = (int)Math.Floor(Math.Log10(Math.Abs(roughNum)));
        var magnitude = Pow10(exponent);
        var normalized = Num(roughStep / magnitude);
        var niceIdx = Array.FindIndex(NiceSteps, s => s >= normalized - 1e-10);
        if (niceIdx == -1)
        {
            magnitude *= 10;
            niceIdx = 0;
        }
        niceIdx += correctionFactor;
        if (niceIdx >= NiceSteps.Length)
        {
            var extraMag = niceIdx / NiceSteps.Length;
            niceIdx %= NiceSteps.Length;
            magnitude *= Pow10(extraMag);
        }
        var formatStep = Dec(NiceSteps[niceIdx]) * magnitude;
        return allowDecimals ? formatStep : Dec(Math.Ceiling(Num(formatStep)));
    }

    private static IReadOnlyList<double> TickOfSingleValue(double value, int tickCount, bool allowDecimals)
    {
        var step = 1m;
        var middle = Dec(value);
        if (middle != decimal.Truncate(middle) && allowDecimals)
        {
            var absVal = Math.Abs(value);
            if (absVal < 1)
            {
                step = Pow10(DigitCount(value) - 1);
                middle = Dec(Math.Floor(Num(middle / step))) * step;
            }
            else if (absVal > 1)
            {
                middle = Dec(Math.Floor(value));
            }
        }
        else if (value == 0)
        {
            middle = Dec(Math.Floor((tickCount - 1) / 2.0));
        }
        else if (!allowDecimals)
        {
            middle = Dec(Math.Floor(value));
        }
        var middleIndex = (int)Math.Floor((tickCount - 1) / 2.0);
        var ticks = new List<double>();
        for (var i = 0; i < tickCount; i++)
        {
            ticks.Add(Num(middle + (i - middleIndex) * step));
        }
        return ticks;
    }

    private static (decimal Step, decimal TickMin, decimal TickMax) CalculateStep(
        double min, double max, int tickCount, bool allowDecimals, int correctionFactor,
        Func<decimal, bool, int, decimal> stepFn)
    {
        if (!double.IsFinite((max - min) / (tickCount - 1)))
        {
            return (0, 0, 0);
        }
        var step = stepFn((Dec(max) - Dec(min)) / (tickCount - 1), allowDecimals, correctionFactor);
        decimal middle;
        if (min <= 0 && max >= 0)
        {
            middle = 0;
        }
        else
        {
            middle = (Dec(min) + Dec(max)) / 2;
            middle -= step == 0 ? 0 : middle % step;
        }
        if (step == 0)
        {
            return (0, middle, middle);
        }
        var belowCount = (int)Math.Ceiling(Num((middle - Dec(min)) / step));
        var upCount = (int)Math.Ceiling(Num((Dec(max) - middle) / step));
        var scaleCount = belowCount + upCount + 1;
        if (scaleCount > tickCount)
        {
            return CalculateStep(min, max, tickCount, allowDecimals, correctionFactor + 1, stepFn);
        }
        if (scaleCount < tickCount)
        {
            upCount = max > 0 ? upCount + (tickCount - scaleCount) : upCount;
            belowCount = max > 0 ? belowCount : belowCount + (tickCount - scaleCount);
        }
        return (step, middle - belowCount * step, middle + upCount * step);
    }

    private static List<double> RangeStep(decimal start, decimal end, decimal step)
    {
        var num = start;
        var i = 0;
        var result = new List<double>();
        while (num < end && i < 100000)
        {
            result.Add(Num(num));
            num += step;
            i++;
        }
        return result;
    }

    public static IReadOnlyList<double> GetNiceTickValues(double min, double max, int tickCount, bool allowDecimals, NiceTicks mode)
    {
        var count = Math.Max(tickCount, 2);
        var (cormin, cormax) = min > max ? (max, min) : (min, max);
        if (double.IsNegativeInfinity(cormin) || double.IsPositiveInfinity(cormax))
        {
            var values = new List<double>();
            if (double.IsPositiveInfinity(cormax))
            {
                values.Add(cormin);
                values.AddRange(Enumerable.Repeat(double.PositiveInfinity, tickCount - 1));
            }
            else
            {
                values.AddRange(Enumerable.Repeat(double.NegativeInfinity, tickCount - 1));
                values.Add(cormax);
            }
            if (min > max)
            {
                values.Reverse();
            }
            return values;
        }
        if (cormin == cormax)
        {
            return TickOfSingleValue(cormin, tickCount, allowDecimals);
        }
        Func<decimal, bool, int, decimal> stepFn = mode == NiceTicks.Snap125 ? Snap125Step : AdaptiveStep;
        try
        {
            var (step, tickMin, tickMax) = CalculateStep(cormin, cormax, count, allowDecimals, 0, stepFn);
            var result = RangeStep(tickMin, tickMax + 0.1m * step, step);
            if (min > max)
            {
                result.Reverse();
            }
            return result;
        }
        catch (OverflowException)
        {
            return D3Ticks.Ticks(cormin, cormax, count);
        }
    }

    public static IReadOnlyList<double> GetTickValuesFixedDomain(double min, double max, int tickCount, bool allowDecimals, NiceTicks mode)
    {
        var (cormin, cormax) = min > max ? (max, min) : (min, max);
        if (double.IsNegativeInfinity(cormin) || double.IsPositiveInfinity(cormax))
        {
            return [min, max];
        }
        if (cormin == cormax)
        {
            return [cormin];
        }
        Func<decimal, bool, int, decimal> stepFn = mode == NiceTicks.Snap125 ? Snap125Step : AdaptiveStep;
        var count = Math.Max(tickCount, 2);
        try
        {
            var step = stepFn((Dec(cormax) - Dec(cormin)) / (count - 1), allowDecimals, 0);
            var values = step <= 0 ? [] : RangeStep(Dec(cormin), Dec(cormax), step);
            values.Add(cormax);
            if (!allowDecimals)
            {
                values = values.Select(v => JsNumber.Round(v)).ToList();
            }
            if (min > max)
            {
                values.Reverse();
            }
            return values;
        }
        catch (OverflowException)
        {
            return [min, max];
        }
    }
}
