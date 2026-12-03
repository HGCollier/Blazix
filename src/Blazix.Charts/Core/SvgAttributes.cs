namespace Blazix.Charts.Core;

/// <summary>
/// An ordered set of SVG attributes, merged the way recharts spreads props: later values win, null removes nothing
/// (it's skipped). Numbers are written as JavaScript writes them.
/// </summary>
internal sealed class SvgAttributes : Dictionary<string, object>
{
    public SvgAttributes() : base(StringComparer.Ordinal) { }

    public SvgAttributes Set(string name, string? value)
    {
        if (value is not null)
        {
            this[name] = value;
        }
        return this;
    }

    public SvgAttributes Set(string name, double? value)
    {
        if (value is { } v)
        {
            this[name] = JsNumber.Format(v);
        }
        return this;
    }

    public SvgAttributes Set(string name, int? value)
    {
        if (value is { } v)
        {
            this[name] = v.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return this;
    }

    public SvgAttributes Merge(IReadOnlyDictionary<string, object>? other)
    {
        if (other is null)
        {
            return this;
        }
        foreach (var (key, value) in other)
        {
            if (value is null)
            {
                continue;
            }
            this[Normalize(key)] = value switch
            {
                double d => JsNumber.Format(d),
                float f => JsNumber.Format(f),
                decimal m => JsNumber.Format((double)m),
                _ => value,
            };
        }
        return this;
    }

    public SvgAttributes With(Action<SvgAttributes> configure)
    {
        configure(this);
        return this;
    }

    public SvgAttributes Copy()
    {
        var copy = new SvgAttributes();
        foreach (var (k, v) in this)
        {
            copy[k] = v;
        }
        return copy;
    }

    /// <summary>React's camelCase SVG props as the attributes the browser reads (<c>strokeWidth</c> → <c>stroke-width</c>).</summary>
    private static string Normalize(string key)
    {
        if (key.Contains('-', StringComparison.Ordinal) || key.Length == 0 || key.All(char.IsLower))
        {
            return key;
        }
        return key switch
        {
            "className" => "class",
            "viewBox" or "preserveAspectRatio" or "gradientTransform" or "gradientUnits" or "patternUnits"
                or "patternTransform" or "clipPathUnits" or "textLength" or "lengthAdjust" or "startOffset"
                or "spreadMethod" or "markerWidth" or "markerHeight" or "refX" or "refY" => key,
            _ => string.Concat(key.Select((c, i) => char.IsUpper(c) && i > 0 ? "-" + char.ToLowerInvariant(c) : c.ToString())),
        };
    }
}
