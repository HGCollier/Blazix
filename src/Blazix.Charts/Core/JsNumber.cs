using System.Globalization;

namespace Blazix.Charts.Core;

/// <summary>
/// Number formatting and coercion that matches JavaScript, so the SVG attributes and labels come out as recharts
/// writes them: <c>String(0.1 + 0.2)</c> is <c>0.30000000000000004</c>, <c>1e21</c> switches to exponent notation.
/// </summary>
internal static class JsNumber
{
    /// <summary>How many formatted numbers <see cref="Format"/> keeps before it starts over.</summary>
    private const int FormattedLimit = 8192;

    // A chart formats thousands of numbers on every redraw, many of them more than once (an area's outline is the top
    // of its fill, and its animation data repeats both). Interpreted, as Blazor WebAssembly runs without AOT, formatting
    // a double costs about twenty times a dictionary lookup.
    [ThreadStatic] private static Dictionary<double, string>? _formatted;

    /// <summary>JavaScript's <c>Number.prototype.toString()</c>: the shortest round-tripping digits, laid out the JS way.</summary>
    public static string Format(double value)
    {
        var formatted = _formatted ??= new Dictionary<double, string>();
        if (formatted.TryGetValue(value, out var known))
        {
            return known;
        }
        if (formatted.Count >= FormattedLimit)
        {
            formatted.Clear();
        }
        var text = FormatUncached(value);
        formatted[value] = text;
        return text;
    }

    private static string FormatUncached(double value)
    {
        if (value == 0)
        {
            return "0";
        }
        // Without an exponent, .NET's shortest round-trip string is already the JS one: the same digits, laid out the
        // same way, so only exponent notation, which .NET starts sooner than JS, needs the work below.
        var plain = value.ToString(CultureInfo.InvariantCulture);
        var e = plain.IndexOf('E');
        if (e < 0)
        {
            return plain;
        }
        var sign = value < 0 ? "-" : "";
        var digits = plain[sign.Length..e].Replace(".", "", StringComparison.Ordinal);
        // The value is 0.d1d2d3... × 10^n, as ECMAScript's Number::toString describes it.
        var n = int.Parse(plain[(e + 1)..], CultureInfo.InvariantCulture) + 1;
        return n switch
        {
            > 0 and <= 21 => sign + digits.PadRight(n, '0'),
            > -6 and <= 0 => sign + "0." + new string('0', -n) + digits,
            _ => sign + digits[0] + (digits.Length > 1 ? "." + digits[1..] : "") + (n > 0 ? "e+" : "e-")
                + Math.Abs(n - 1).ToString(CultureInfo.InvariantCulture),
        };
    }

    /// <summary>JavaScript's <c>Math.round</c>: halves round toward positive infinity.</summary>
    public static double Round(double value) => Math.Floor(value + 0.5);

    /// <summary><c>round()</c> from recharts: four decimals, and never negative zero.</summary>
    public static double Round4(double value)
    {
        var rounded = Round(value * 10000) / 10000;
        return rounded == 0 ? 0 : rounded;
    }

    /// <summary>A value as <c>round()</c> in recharts leaves it, formatted for a path.</summary>
    public static string R4(double value) => Format(Round4(value));

    /// <summary>JavaScript's <c>Number(value)</c>, for the values charts read from data.</summary>
    public static double ToNumber(object? value) => value switch
    {
        null => 0,
        double d => d,
        float f => f,
        int i => i,
        long l => l,
        decimal m => (double)m,
        short s => s,
        byte b => b,
        sbyte sb => sb,
        ushort us => us,
        uint ui => ui,
        ulong ul => ul,
        bool flag => flag ? 1 : 0,
        DateTime dt => (dt.ToUniversalTime() - DateTime.UnixEpoch).TotalMilliseconds,
        DateTimeOffset dto => dto.ToUnixTimeMilliseconds(),
        DateOnly date => (date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) - DateTime.UnixEpoch).TotalMilliseconds,
        string str => ParseString(str),
        _ => double.NaN,
    };

    private static double ParseString(string str)
    {
        var trimmed = str.Trim();
        if (trimmed.Length == 0)
        {
            return 0;
        }
        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN;
    }

    /// <summary><c>isNumber</c> from recharts: a number that isn't NaN.</summary>
    public static bool IsNumber(object? value) => IsNumeric(value) && !double.IsNaN(ToNumber(value));

    /// <summary>A CLR numeric type (what JavaScript calls <c>typeof x === 'number'</c>).</summary>
    public static bool IsNumeric(object? value) => value is double or float or int or long or decimal or short or byte
        or sbyte or ushort or uint or ulong;

    /// <summary><c>isNumOrStr</c> from recharts.</summary>
    public static bool IsNumOrStr(object? value) => value is string || IsNumber(value);

    /// <summary><c>isWellBehavedNumber</c> from recharts: finite.</summary>
    public static bool IsWellBehaved(double? value) => value is { } v && double.IsFinite(v);

    /// <summary><c>Math.sign</c>, as <c>mathSign</c> in recharts uses it (0 for 0).</summary>
    public static int Sign(double value) => value == 0 ? 0 : value > 0 ? 1 : -1;

    /// <summary>JavaScript's <c>String(value)</c>, for labels and tooltip text.</summary>
    public static string ToDisplayString(object? value) => value switch
    {
        null => "",
        string s => s,
        bool b => b ? "true" : "false",
        double or float or int or long or decimal or short or byte or sbyte or ushort or uint or ulong => Format(ToNumber(value)),
        IFormattable f => f.ToString(null, CultureInfo.CurrentCulture),
        _ => value.ToString() ?? "",
    };

    /// <summary>
    /// <c>getPercentValue</c> from recharts: a number, or a percentage string of <paramref name="totalValue"/>, else the default.
    /// </summary>
    public static double GetPercentValue(object? percent, double totalValue, double defaultValue = 0, bool validate = false)
    {
        if (!IsNumber(percent) && percent is not string)
        {
            return defaultValue;
        }
        double value;
        if (percent is string s && s.EndsWith('%'))
        {
            var number = s[..^1];
            if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var ratio))
            {
                return defaultValue;
            }
            value = totalValue * ratio / 100;
        }
        else
        {
            value = ToNumber(percent);
        }
        if (double.IsNaN(value))
        {
            value = defaultValue;
        }
        if (validate && value > totalValue)
        {
            value = totalValue;
        }
        return value;
    }
}
