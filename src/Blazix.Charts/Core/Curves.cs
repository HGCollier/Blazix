namespace Blazix.Charts.Core;

/// <summary>A d3-shape curve: turns the points of a line or area into path commands.</summary>
internal interface ICurve
{
    void AreaStart();
    void AreaEnd();
    void LineStart();
    void LineEnd();
    void Point(double x, double y);
}

/// <summary>The drawing surface curves write to: a <see cref="PathBuilder"/>, or one that swaps x and y.</summary>
internal interface IPathContext
{
    void MoveTo(double x, double y);
    void LineTo(double x, double y);
    void BezierCurveTo(double x1, double y1, double x2, double y2, double x, double y);
    void ClosePath();
}

internal sealed class PathContext(PathBuilder path) : IPathContext
{
    public void MoveTo(double x, double y) => path.MoveTo(x, y);
    public void LineTo(double x, double y) => path.LineTo(x, y);
    public void BezierCurveTo(double x1, double y1, double x2, double y2, double x, double y) => path.BezierCurveTo(x1, y1, x2, y2, x, y);
    public void ClosePath() => path.ClosePath();
}

/// <summary>d3's <c>ReflectContext</c>, which <c>curveMonotoneY</c> draws through.</summary>
#pragma warning disable S2234 // Swapping x and y is the point.
internal sealed class ReflectContext(IPathContext context) : IPathContext
{
    public void MoveTo(double x, double y) => context.MoveTo(y, x);
    public void LineTo(double x, double y) => context.LineTo(y, x);
    public void BezierCurveTo(double x1, double y1, double x2, double y2, double x, double y) => context.BezierCurveTo(y1, x1, y2, x2, y, x);
    public void ClosePath() => context.ClosePath();
}
#pragma warning restore S2234

internal static class Curves
{
    /// <summary><c>getCurveFactory</c> from recharts: <c>monotone</c> and <c>bump</c> pick X or Y by the chart's layout.</summary>
    public static Func<IPathContext, ICurve> Factory(CurveType type, ChartLayout? layout)
    {
        var vertical = layout == ChartLayout.Vertical;
        return type switch
        {
            CurveType.Basis => c => new BasisCurve(c),
            CurveType.BasisClosed => c => new BasisClosedCurve(c),
            CurveType.BasisOpen => c => new BasisOpenCurve(c),
            CurveType.BumpX => c => new BumpCurve(c, true),
            CurveType.BumpY => c => new BumpCurve(c, false),
            CurveType.Bump => layout is null ? c => new LinearCurve(c) : c => new BumpCurve(c, !vertical),
            CurveType.LinearClosed => c => new LinearClosedCurve(c),
            CurveType.MonotoneX => c => new MonotoneCurve(c),
            CurveType.MonotoneY => c => new MonotoneCurve(new ReflectContext(c), swap: true),
            CurveType.Monotone => layout is null
                ? c => new LinearCurve(c)
                : vertical
                    ? c => new MonotoneCurve(new ReflectContext(c), swap: true)
                    : c => new MonotoneCurve(c),
            CurveType.Natural => c => new NaturalCurve(c),
            CurveType.Step => c => new StepCurve(c, 0.5),
            CurveType.StepBefore => c => new StepCurve(c, 0),
            CurveType.StepAfter => c => new StepCurve(c, 1),
            _ => c => new LinearCurve(c),
        };
    }

    // JavaScript truthiness of the curves' `_line` flag, which is undefined (NaN-like), 0, 1 or NaN.
    internal static bool Truthy(double v) => v != 0 && !double.IsNaN(v);
}

internal sealed class LinearCurve(IPathContext context) : ICurve
{
    private double _line = double.NaN;
    private int _point;

    public void AreaStart() => _line = 0;
    public void AreaEnd() => _line = double.NaN;
    public void LineStart() => _point = 0;

    public void LineEnd()
    {
        if (Curves.Truthy(_line) || (_line != 0 && _point == 1))
        {
            context.ClosePath();
        }
        _line = 1 - _line;
    }

    public void Point(double x, double y)
    {
        switch (_point)
        {
            case 0:
                _point = 1;
                if (Curves.Truthy(_line))
                {
                    context.LineTo(x, y);
                }
                else
                {
                    context.MoveTo(x, y);
                }
                break;
            case 1:
                _point = 2;
                context.LineTo(x, y);
                break;
            default:
                context.LineTo(x, y);
                break;
        }
    }
}

internal sealed class LinearClosedCurve(IPathContext context) : ICurve
{
    private int _point;

    public void AreaStart()
    {
        // A closed line has no separate area pass in d3.
    }

    public void AreaEnd()
    {
        // As AreaStart.
    }

    public void LineStart() => _point = 0;

    public void LineEnd()
    {
        if (_point != 0)
        {
            context.ClosePath();
        }
    }

    public void Point(double x, double y)
    {
        if (_point != 0)
        {
            context.LineTo(x, y);
        }
        else
        {
            _point = 1;
            context.MoveTo(x, y);
        }
    }
}

internal class BasisCurve(IPathContext context) : ICurve
{
    protected readonly IPathContext Context = context;
    protected double Line = double.NaN;
    protected int PointIndex;
    protected double X0, X1, Y0, Y1;

    protected void BasisPoint(double x, double y) => Context.BezierCurveTo(
        (2 * X0 + X1) / 3,
        (2 * Y0 + Y1) / 3,
        (X0 + 2 * X1) / 3,
        (Y0 + 2 * Y1) / 3,
        (X0 + 4 * X1 + x) / 6,
        (Y0 + 4 * Y1 + y) / 6);

    public virtual void AreaStart() => Line = 0;
    public virtual void AreaEnd() => Line = double.NaN;

    public virtual void LineStart()
    {
        X0 = X1 = Y0 = Y1 = double.NaN;
        PointIndex = 0;
    }

    public virtual void LineEnd()
    {
        switch (PointIndex)
        {
            case 3:
                BasisPoint(X1, Y1);
                Context.LineTo(X1, Y1);
                break;
            case 2:
                Context.LineTo(X1, Y1);
                break;
        }
        if (Curves.Truthy(Line) || (Line != 0 && PointIndex == 1))
        {
            Context.ClosePath();
        }
        Line = 1 - Line;
    }

    public virtual void Point(double x, double y)
    {
        switch (PointIndex)
        {
            case 0:
                PointIndex = 1;
                if (Curves.Truthy(Line))
                {
                    Context.LineTo(x, y);
                }
                else
                {
                    Context.MoveTo(x, y);
                }
                break;
            case 1:
                PointIndex = 2;
                break;
            case 2:
                PointIndex = 3;
                Context.LineTo((5 * X0 + X1) / 6, (5 * Y0 + Y1) / 6);
                BasisPoint(x, y);
                break;
            default:
                BasisPoint(x, y);
                break;
        }
        X0 = X1;
        X1 = x;
        Y0 = Y1;
        Y1 = y;
    }
}

internal sealed class BasisClosedCurve(IPathContext context) : BasisCurve(context)
{
    private double _x2, _x3, _x4, _y2, _y3, _y4;

    public override void AreaStart()
    {
        // A closed basis has no separate area pass in d3.
    }

    public override void AreaEnd()
    {
        // As AreaStart.
    }

    public override void LineStart()
    {
        X0 = X1 = _x2 = _x3 = _x4 = Y0 = Y1 = _y2 = _y3 = _y4 = double.NaN;
        PointIndex = 0;
    }

    public override void LineEnd()
    {
        switch (PointIndex)
        {
            case 1:
                Context.MoveTo(_x2, _y2);
                Context.ClosePath();
                break;
            case 2:
                Context.MoveTo((_x2 + 2 * _x3) / 3, (_y2 + 2 * _y3) / 3);
                Context.LineTo((_x3 + 2 * _x2) / 3, (_y3 + 2 * _y2) / 3);
                Context.ClosePath();
                break;
            case 3:
                Point(_x2, _y2);
                Point(_x3, _y3);
                Point(_x4, _y4);
                break;
        }
    }

    public override void Point(double x, double y)
    {
        switch (PointIndex)
        {
            case 0:
                PointIndex = 1;
                _x2 = x;
                _y2 = y;
                break;
            case 1:
                PointIndex = 2;
                _x3 = x;
                _y3 = y;
                break;
            case 2:
                PointIndex = 3;
                _x4 = x;
                _y4 = y;
                Context.MoveTo((X0 + 4 * X1 + x) / 6, (Y0 + 4 * Y1 + y) / 6);
                break;
            default:
                BasisPoint(x, y);
                break;
        }
        X0 = X1;
        X1 = x;
        Y0 = Y1;
        Y1 = y;
    }
}

internal sealed class BasisOpenCurve(IPathContext context) : BasisCurve(context)
{
    public override void LineEnd()
    {
        if (Curves.Truthy(Line) || (Line != 0 && PointIndex == 3))
        {
            Context.ClosePath();
        }
        Line = 1 - Line;
    }

    public override void Point(double x, double y)
    {
        switch (PointIndex)
        {
            case 0:
                PointIndex = 1;
                break;
            case 1:
                PointIndex = 2;
                break;
            case 2:
                PointIndex = 3;
                var x0 = (X0 + 4 * X1 + x) / 6;
                var y0 = (Y0 + 4 * Y1 + y) / 6;
                if (Curves.Truthy(Line))
                {
                    Context.LineTo(x0, y0);
                }
                else
                {
                    Context.MoveTo(x0, y0);
                }
                break;
            case 3:
                PointIndex = 4;
                BasisPoint(x, y);
                break;
            default:
                BasisPoint(x, y);
                break;
        }
        X0 = X1;
        X1 = x;
        Y0 = Y1;
        Y1 = y;
    }
}

internal sealed class BumpCurve(IPathContext context, bool alongX) : ICurve
{
    private double _line = double.NaN;
    private int _point;
    private double _x0, _y0;

    public void AreaStart() => _line = 0;
    public void AreaEnd() => _line = double.NaN;
    public void LineStart() => _point = 0;

    public void LineEnd()
    {
        if (Curves.Truthy(_line) || (_line != 0 && _point == 1))
        {
            context.ClosePath();
        }
        _line = 1 - _line;
    }

    public void Point(double x, double y)
    {
        switch (_point)
        {
            case 0:
                _point = 1;
                if (Curves.Truthy(_line))
                {
                    context.LineTo(x, y);
                }
                else
                {
                    context.MoveTo(x, y);
                }
                break;
            default:
                _point = 2;
                if (alongX)
                {
                    _x0 = (_x0 + x) / 2;
                    context.BezierCurveTo(_x0, _y0, _x0, y, x, y);
                }
                else
                {
                    _y0 = (_y0 + y) / 2;
                    context.BezierCurveTo(_x0, _y0, x, _y0, x, y);
                }
                break;
        }
        _x0 = x;
        _y0 = y;
    }
}

/// <summary>d3's <c>curveMonotoneX</c>; with <paramref name="swap"/>, <c>curveMonotoneY</c> (points arrive as y, x).</summary>
internal sealed class MonotoneCurve(IPathContext context, bool swap = false) : ICurve
{
    private double _line = double.NaN;
    private int _point;
    private double _x0, _x1, _y0, _y1, _t0;

    private static int SignOf(double x) => x < 0 ? -1 : 1;

    private double Slope3(double x2, double y2)
    {
        var h0 = _x1 - _x0;
        var h1 = x2 - _x1;
        // JavaScript's `h0 || h1 < 0 && -0`: a zero width divides by -0 (or 0) to give ±Infinity.
        var d0 = h0 != 0 ? h0 : h1 < 0 ? -0.0 : 0.0;
        var d1 = h1 != 0 ? h1 : h0 < 0 ? -0.0 : 0.0;
        var s0 = (_y1 - _y0) / d0;
        var s1 = (y2 - _y1) / d1;
        var p = (s0 * h1 + s1 * h0) / (h0 + h1);
        var result = (SignOf(s0) + SignOf(s1)) * Math.Min(Math.Min(Math.Abs(s0), Math.Abs(s1)), 0.5 * Math.Abs(p));
        return double.IsNaN(result) || result == 0 ? 0 : result;
    }

    private double Slope2(double t)
    {
        var h = _x1 - _x0;
        return h != 0 ? (3 * (_y1 - _y0) / h - t) / 2 : t;
    }

    private void Hermite(double t0, double t1)
    {
        var dx = (_x1 - _x0) / 3;
        context.BezierCurveTo(_x0 + dx, _y0 + dx * t0, _x1 - dx, _y1 - dx * t1, _x1, _y1);
    }

    public void AreaStart() => _line = 0;
    public void AreaEnd() => _line = double.NaN;

    public void LineStart()
    {
        _x0 = _x1 = _y0 = _y1 = _t0 = double.NaN;
        _point = 0;
    }

    public void LineEnd()
    {
        switch (_point)
        {
            case 2:
                context.LineTo(_x1, _y1);
                break;
            case 3:
                Hermite(_t0, Slope2(_t0));
                break;
        }
        if (Curves.Truthy(_line) || (_line != 0 && _point == 1))
        {
            context.ClosePath();
        }
        _line = 1 - _line;
    }

    public void Point(double x, double y)
    {
        if (swap)
        {
            (x, y) = (y, x);
        }
        var t1 = double.NaN;
        if (x == _x1 && y == _y1)
        {
            return;
        }
        switch (_point)
        {
            case 0:
                _point = 1;
                if (Curves.Truthy(_line))
                {
                    context.LineTo(x, y);
                }
                else
                {
                    context.MoveTo(x, y);
                }
                break;
            case 1:
                _point = 2;
                break;
            case 2:
                _point = 3;
                t1 = Slope3(x, y);
                Hermite(Slope2(t1), t1);
                break;
            default:
                t1 = Slope3(x, y);
                Hermite(_t0, t1);
                break;
        }
        _x0 = _x1;
        _x1 = x;
        _y0 = _y1;
        _y1 = y;
        _t0 = t1;
    }
}

internal sealed class NaturalCurve(IPathContext context) : ICurve
{
    private double _line = double.NaN;
    private List<double> _x = [];
    private List<double> _y = [];

    public void AreaStart() => _line = 0;
    public void AreaEnd() => _line = double.NaN;

    public void LineStart()
    {
        _x = [];
        _y = [];
    }

    public void LineEnd()
    {
        var n = _x.Count;
        if (n > 0)
        {
            if (Curves.Truthy(_line))
            {
                context.LineTo(_x[0], _y[0]);
            }
            else
            {
                context.MoveTo(_x[0], _y[0]);
            }
            if (n == 2)
            {
                context.LineTo(_x[1], _y[1]);
            }
            else if (n > 2)
            {
                var (ax, bx) = ControlPoints(_x);
                var (ay, by) = ControlPoints(_y);
                for (int i0 = 0, i1 = 1; i1 < n; ++i0, ++i1)
                {
                    context.BezierCurveTo(ax[i0], ay[i0], bx[i0], by[i0], _x[i1], _y[i1]);
                }
            }
        }
        if (Curves.Truthy(_line) || (_line != 0 && n == 1))
        {
            context.ClosePath();
        }
        _line = 1 - _line;
    }

    public void Point(double x, double y)
    {
        _x.Add(x);
        _y.Add(y);
    }

    private static (double[] A, double[] B) ControlPoints(List<double> x)
    {
        var n = x.Count - 1;
        var a = new double[n];
        var b = new double[n];
        var r = new double[n];
        a[0] = 0;
        b[0] = 2;
        r[0] = x[0] + 2 * x[1];
        for (var i = 1; i < n - 1; ++i)
        {
            a[i] = 1;
            b[i] = 4;
            r[i] = 4 * x[i] + 2 * x[i + 1];
        }
        a[n - 1] = 2;
        b[n - 1] = 7;
        r[n - 1] = 8 * x[n - 1] + x[n];
        for (var i = 1; i < n; ++i)
        {
            var m = a[i] / b[i - 1];
            b[i] -= m;
            r[i] -= m * r[i - 1];
        }
        a[n - 1] = r[n - 1] / b[n - 1];
        for (var i = n - 2; i >= 0; --i)
        {
            a[i] = (r[i] - a[i + 1]) / b[i];
        }
        b[n - 1] = (x[n] + a[n - 1]) / 2;
        for (var i = 0; i < n - 1; ++i)
        {
            b[i] = 2 * x[i + 1] - a[i + 1];
        }
        return (a, b);
    }
}

internal sealed class StepCurve(IPathContext context, double t) : ICurve
{
    private double _t = t;
    private double _line = double.NaN;
    private int _point;
    private double _x, _y;

    public void AreaStart() => _line = 0;
    public void AreaEnd() => _line = double.NaN;

    public void LineStart()
    {
        _x = _y = double.NaN;
        _point = 0;
    }

    public void LineEnd()
    {
        if (_t is > 0 and < 1 && _point == 2)
        {
            context.LineTo(_x, _y);
        }
        if (Curves.Truthy(_line) || (_line != 0 && _point == 1))
        {
            context.ClosePath();
        }
        if (_line >= 0)
        {
            _t = 1 - _t;
            _line = 1 - _line;
        }
    }

    public void Point(double x, double y)
    {
        switch (_point)
        {
            case 0:
                _point = 1;
                if (Curves.Truthy(_line))
                {
                    context.LineTo(x, y);
                }
                else
                {
                    context.MoveTo(x, y);
                }
                break;
            default:
                _point = 2;
                if (_t <= 0)
                {
                    context.LineTo(_x, y);
                    context.LineTo(x, y);
                }
                else
                {
                    var x1 = _x * (1 - _t) + x * _t;
                    context.LineTo(x1, _y);
                    context.LineTo(x1, y);
                }
                break;
        }
        _x = x;
        _y = y;
    }
}
