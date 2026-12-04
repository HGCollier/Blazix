using System.Text;

namespace Blazix.Charts.Core;

/// <summary>
/// d3-path's <c>Path</c>: builds an SVG path string. The d3-shape recharts bundles (victory-vendor) writes full precision;
/// pass <c>digits</c> to round as newer d3-shape does.
/// </summary>
internal sealed class PathBuilder
{
    private const double Epsilon = 1e-6;
    private const double Tau = 2 * Math.PI;
    private const double TauEpsilon = Tau - Epsilon;

    private readonly StringBuilder _sb = new();
    private readonly double _k;
    private readonly bool _round;
    private double? _x0, _y0, _x1, _y1;

    public PathBuilder(int? digits = null)
    {
        if (digits is { } d and <= 15)
        {
            _round = true;
            _k = Math.Pow(10, d);
        }
    }

    private string N(double value) => JsNumber.Format(_round ? JsNumber.Round(value * _k) / _k : value);

    public void MoveTo(double x, double y)
    {
        _x0 = _x1 = x;
        _y0 = _y1 = y;
        _sb.Append('M').Append(N(x)).Append(',').Append(N(y));
    }

    public void ClosePath()
    {
        if (_x1 != null)
        {
            _x1 = _x0;
            _y1 = _y0;
            _sb.Append('Z');
        }
    }

    public void LineTo(double x, double y)
    {
        _x1 = x;
        _y1 = y;
        _sb.Append('L').Append(N(x)).Append(',').Append(N(y));
    }

    public void BezierCurveTo(double x1, double y1, double x2, double y2, double x, double y)
    {
        _x1 = x;
        _y1 = y;
        _sb.Append('C').Append(N(x1)).Append(',').Append(N(y1)).Append(',').Append(N(x2)).Append(',').Append(N(y2))
            .Append(',').Append(N(x)).Append(',').Append(N(y));
    }

    public void Rect(double x, double y, double w, double h)
    {
        _x0 = _x1 = x;
        _y0 = _y1 = y;
        _sb.Append('M').Append(N(x)).Append(',').Append(N(y)).Append('h').Append(N(w)).Append('v').Append(N(h))
            .Append('h').Append(N(-w)).Append('Z');
    }

    public void Arc(double x, double y, double r, double a0, double a1, bool ccw = false)
    {
        var dx = r * Math.Cos(a0);
        var dy = r * Math.Sin(a0);
        var x0 = x + dx;
        var y0 = y + dy;
        var cw = ccw ? 0 : 1;
        var da = ccw ? a0 - a1 : a1 - a0;

        if (_x1 == null)
        {
            _sb.Append('M').Append(N(x0)).Append(',').Append(N(y0));
        }
        else if (Math.Abs(_x1.Value - x0) > Epsilon || Math.Abs(_y1!.Value - y0) > Epsilon)
        {
            _sb.Append('L').Append(N(x0)).Append(',').Append(N(y0));
        }

        if (r == 0)
        {
            return;
        }
        if (da < 0)
        {
            da = da % Tau + Tau;
        }
        if (da > TauEpsilon)
        {
            _x1 = x0;
            _y1 = y0;
            _sb.Append('A').Append(N(r)).Append(',').Append(N(r)).Append(",0,1,").Append(cw).Append(',')
                .Append(N(x - dx)).Append(',').Append(N(y - dy))
                .Append('A').Append(N(r)).Append(',').Append(N(r)).Append(",0,1,").Append(cw).Append(',')
                .Append(N(x0)).Append(',').Append(N(y0));
        }
        else if (da > Epsilon)
        {
            _x1 = x + r * Math.Cos(a1);
            _y1 = y + r * Math.Sin(a1);
            _sb.Append('A').Append(N(r)).Append(',').Append(N(r)).Append(",0,").Append(da >= Math.PI ? 1 : 0).Append(',')
                .Append(cw).Append(',').Append(N(_x1.Value)).Append(',').Append(N(_y1.Value));
        }
    }

    public bool IsEmpty => _sb.Length == 0;

    public override string ToString() => _sb.ToString();
}
