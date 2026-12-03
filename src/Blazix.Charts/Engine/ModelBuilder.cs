using Blazix.Charts.Core;

namespace Blazix.Charts.Engine;

/// <summary>
/// Computes a <see cref="ChartModel"/> from a chart's elements: a port of recharts' selectors (axis domains, nice
/// ticks, scales, offsets, stacking, bar positions, and the series' geometry).
/// </summary>
internal sealed partial class ModelBuilder
{
    private const double DefaultYAxisWidth = 60;

    private readonly ChartContext _ctx;
    private readonly IReadOnlyList<object?> _data;
    private readonly ChartLayout _layout;
    private readonly List<AxisSettings> _xAxes = [];
    private readonly List<AxisSettings> _yAxes = [];
    private readonly Dictionary<(AxisKind Kind, string Id), Dictionary<string, double[][]>?> _stackCache = [];
    private Offset _offset = new(0, 0, 0, 0, 0, 0, 0);

    private ModelBuilder(ChartContext ctx)
    {
        _ctx = ctx;
        _data = ctx.Data.Items;
        _layout = ctx.Layout;
    }

    private object? Get(object? entry, DataKey? key) => _ctx.Data.Get(entry, key);

    public static ChartModel Build(ChartContext ctx) => new ModelBuilder(ctx).Run();

    private ChartModel Run()
    {
        CollectCartesianAxes();
        _offset = ComputeOffset();
        var model = new ChartModel
        {
            Width = _ctx.Width,
            Height = _ctx.Height,
            Offset = _offset,
            Layout = _layout,
        };
        if (_ctx.IsPolar)
        {
            BuildPolar(model);
        }
        else
        {
            BuildCartesian(model);
        }
        BuildLegendPayload(model);
        return model;
    }

    // ------------------------------------------------------------------ settings

    private static bool IsCategoricalAxis(ChartLayout layout, AxisKind axisKind) =>
        (layout == ChartLayout.Horizontal && axisKind == AxisKind.XAxis)
        || (layout == ChartLayout.Vertical && axisKind == AxisKind.YAxis)
        || (layout == ChartLayout.Centric && axisKind == AxisKind.AngleAxis)
        || (layout == ChartLayout.Radial && axisKind == AxisKind.RadiusAxis);

    private static AxisSettings FromCartesian(CartesianAxisBase axis)
    {
        var isX = axis is XAxis;
        var x = axis as XAxis;
        var y = axis as YAxis;
        return new AxisSettings
        {
            Kind = axis.AxisKind,
            Id = axis.AxisIdValue,
            DataKey = DataKey.Of(axis.DataKey, axis.DataKeySelector),
            // XAxis defaults to category and YAxis to number, whatever the layout (recharts' implicit axis types).
            Type = axis.Type == AxisType.Auto ? (isX ? AxisType.Category : AxisType.Number) : axis.Type,
            Scale = axis.Scale,
            Domain = axis.Domain,
            AllowDataOverflow = axis.AllowDataOverflow,
            AllowDecimals = axis.AllowDecimals,
            AllowDuplicatedCategory = axis.AllowDuplicatedCategory,
            IncludeHidden = axis.IncludeHidden,
            Reversed = axis.Reversed,
            Hide = axis.Hide,
            Mirror = axis.Mirror,
            TickCount = axis.TickCount,
            Ticks = axis.Ticks,
            NiceTicks = axis.NiceTicks,
            Padding = x?.Padding ?? y!.Padding,
            Side = isX ? (x!.Orientation == XAxisOrientation.Top ? AxisSide.Top : AxisSide.Bottom) : (y!.Orientation == YAxisOrientation.Right ? AxisSide.Right : AxisSide.Left),
            Height = x?.Height ?? 0,
            Width = y is null ? 0 : (y.Width.IsAuto ? y.MeasuredWidth ?? DefaultYAxisWidth : y.Width.Pixels!.Value),
            Interval = axis.Interval,
            MinTickGap = axis.MinTickGap,
            Angle = axis.Angle,
            TickFormatter = axis.TickFormatter,
            Unit = axis.Unit,
            ShowTick = axis.Tick.Show,
            Cartesian = axis,
        };
    }

    private static AxisSettings ImplicitXAxis(string id) => new()
    {
        Kind = AxisKind.XAxis, Id = id, Type = AxisType.Category, Hide = true, Height = 30, Side = AxisSide.Bottom, TickCount = 5,
    };

    private static AxisSettings ImplicitYAxis(string id) => new()
    {
        Kind = AxisKind.YAxis, Id = id, Type = AxisType.Number, Hide = true, Width = DefaultYAxisWidth, Side = AxisSide.Left,
        TickCount = 5, Domain = AxisDomain.Range(0, DomainBound.Auto),
    };

    private void CollectCartesianAxes()
    {
        // The first axis registered with an id wins, as recharts keeps one settings object per id.
        foreach (var axis in _ctx.All<XAxis>().DistinctBy(a => a.XAxisId))
        {
            _xAxes.Add(FromCartesian(axis));
        }
        foreach (var axis in _ctx.All<YAxis>().DistinctBy(a => a.YAxisId))
        {
            _yAxes.Add(FromCartesian(axis));
        }
    }

    private AxisSettings XAxisSettings(string id) => _xAxes.FirstOrDefault(a => a.Id == id) ?? ImplicitXAxis(id);
    private AxisSettings YAxisSettings(string id) => _yAxes.FirstOrDefault(a => a.Id == id) ?? ImplicitYAxis(id);

    // ------------------------------------------------------------------ offset

    private Offset ComputeOffset()
    {
        var margin = _ctx.Margin;
        double left = margin.Left, right = margin.Right, top = margin.Top, bottom = margin.Bottom;
        foreach (var y in _yAxes.Where(a => a is { Mirror: false, Hide: false }))
        {
            if (y.Side == AxisSide.Left)
            {
                left += y.Width;
            }
            else
            {
                right += y.Width;
            }
        }
        foreach (var x in _xAxes.Where(a => a is { Mirror: false, Hide: false }))
        {
            if (x.Side == AxisSide.Top)
            {
                top += x.Height;
            }
            else
            {
                bottom += x.Height;
            }
        }
        var brushBottom = bottom;
        var legend = _ctx.All<Legend>().FirstOrDefault();
        if (legend is not null)
        {
            var (boxWidth, boxHeight) = _ctx.LegendSize;
            var layout = legend.Layout;
            var align = legend.Align;
            var verticalAlign = legend.VerticalAlign;
            if ((layout == LegendLayout.Vertical || (layout == LegendLayout.Horizontal && verticalAlign == VerticalAlign.Middle))
                && align != HorizontalAlign.Center)
            {
                if (align == HorizontalAlign.Left)
                {
                    left += boxWidth;
                }
                else
                {
                    right += boxWidth;
                }
            }
            else if ((layout == LegendLayout.Horizontal || (layout == LegendLayout.Vertical && align == HorizontalAlign.Center))
                && verticalAlign != VerticalAlign.Middle)
            {
                if (verticalAlign == VerticalAlign.Top)
                {
                    top += boxHeight;
                }
                else
                {
                    bottom += boxHeight;
                }
            }
        }
        var width = _ctx.Width - left - right;
        var height = _ctx.Height - top - bottom;
        return new Offset(top, right, bottom, left, Math.Max(width, 0), Math.Max(height, 0), brushBottom);
    }

    // ------------------------------------------------------------------ graphical items

    private sealed record ItemRef(SeriesBase Element, SeriesKind Kind, DataKey? DataKey, string? StackId, bool Hide,
        string XAxisId, string YAxisId, string AngleAxisId, string RadiusAxisId, Length? BarSize, double? MaxBarSize);

    private static ItemRef Ref(SeriesBase s) => s switch
    {
        Area a => new ItemRef(a, SeriesKind.Area, DataKey.Of(a.DataKey, a.DataKeySelector), a.StackId, a.Hide, a.XAxisId, a.YAxisId, "0", "0", null, null),
        Bar b => new ItemRef(b, SeriesKind.Bar, DataKey.Of(b.DataKey, b.DataKeySelector), b.StackId, b.Hide, b.XAxisId, b.YAxisId, "0", "0", b.BarSize, b.MaxBarSize),
        Line l => new ItemRef(l, SeriesKind.Line, DataKey.Of(l.DataKey, l.DataKeySelector), null, l.Hide, l.XAxisId, l.YAxisId, "0", "0", null, null),
        Radar r => new ItemRef(r, SeriesKind.Radar, DataKey.Of(r.DataKey, r.DataKeySelector), null, r.Hide, "0", "0", r.AngleAxisId, r.RadiusAxisId, null, null),
        RadialBar rb => new ItemRef(rb, SeriesKind.RadialBar, DataKey.Of(rb.DataKey, rb.DataKeySelector), rb.StackId, rb.Hide, "0", "0", rb.AngleAxisId, rb.RadiusAxisId, rb.BarSize, rb.MaxBarSize),
        PieBase p => new ItemRef(p, SeriesKind.Pie, DataKey.Of(p.DataKey, p.DataKeySelector), null, p.Hide, "0", "0", "0", "0", null, null),
        _ => throw new InvalidOperationException(),
    };

    private IEnumerable<ItemRef> CartesianItems() =>
        _ctx.All<SeriesBase>().Where(s => s is Area or Bar or Line).Select(Ref);

    private IEnumerable<ItemRef> PolarItems() =>
        _ctx.All<SeriesBase>().Where(s => s is Radar or RadialBar or PieBase).Select(Ref);

    private static bool MatchesAxis(ItemRef item, AxisSettings axis) => axis.Kind switch
    {
        AxisKind.XAxis => item.XAxisId == axis.Id,
        AxisKind.YAxis => item.YAxisId == axis.Id,
        AxisKind.AngleAxis => item.AngleAxisId == axis.Id,
        AxisKind.RadiusAxis => item.RadiusAxisId == axis.Id,
        _ => false,
    };

    private List<ItemRef> ItemsOfAxis(AxisSettings axis)
    {
        var items = axis.Kind.IsCartesian() ? CartesianItems() : PolarItems();
        return items.Where(i => MatchesAxis(i, axis)).Where(i => axis.IncludeHidden || !i.Hide).ToList();
    }

    // ------------------------------------------------------------------ axis computation

    private IReadOnlyList<object?> AppliedValues(AxisSettings axis, IReadOnlyList<ItemRef> items)
    {
        if (axis.DataKey is not null)
        {
            return _data.Select(e => Get(e, axis.DataKey)).ToList();
        }
        if (items.Count > 0)
        {
            return items.SelectMany(item => _data.Select(e => Get(e, item.DataKey))).ToList();
        }
        return _data.ToList();
    }

    private static double? MakeNumber(object? value)
    {
        if (JsNumber.IsNumOrStr(value) || value is DateTime or DateTimeOffset or DateOnly)
        {
            var n = JsNumber.ToNumber(value);
            if (double.IsFinite(n))
            {
                return n;
            }
        }
        return null;
    }

    private static (double Min, double Max)? MakeDomain(object? value)
    {
        if (DataAccess.IsArray(value))
        {
            var items = DataAccess.Items(value);
            if (items.Count >= 2 && MakeNumber(items[0]) is { } a && MakeNumber(items[1]) is { } b)
            {
                return (a, b);
            }
            return null;
        }
        return MakeNumber(value) is { } n ? (n, n) : null;
    }

    private static (double, double)? MergeDomains(params (double Min, double Max)?[] domains)
    {
        var all = domains.Where(d => d is not null).Select(d => d!.Value).ToList();
        if (all.Count == 0)
        {
            return null;
        }
        return (all.Min(d => Math.Min(d.Min, d.Max)), all.Max(d => Math.Max(d.Min, d.Max)));
    }

    private static bool IsWellFormedNumberDomain(IReadOnlyList<object?>? domain) =>
        domain is { Count: 2 } && JsNumber.IsNumeric(domain[0]) && JsNumber.IsNumeric(domain[1])
        && double.IsFinite(JsNumber.ToNumber(domain[0])) && double.IsFinite(JsNumber.ToNumber(domain[1]));

    /// <summary>recharts' <c>getDomainDefinition</c>: the domain, else one from <c>ticks</c>, else <c>[0, 'auto']</c>.</summary>
    private static AxisDomain DomainDefinition(AxisSettings axis)
    {
        if (axis.Domain is not null)
        {
            return axis.Domain;
        }
        if (axis.Ticks is { Count: > 0 } ticks)
        {
            if (axis.Type == AxisType.Number)
            {
                var numbers = ticks.Select(MakeNumber).Where(n => n is not null).Select(n => n!.Value).ToList();
                if (numbers.Count > 0)
                {
                    return AxisDomain.Range(numbers.Min(), numbers.Max());
                }
            }
            else
            {
                return AxisDomain.Of(ticks.Select(t => (object?)JsNumber.ToDisplayString(t)).ToArray());
            }
        }
        return AxisDomain.Range(0, DomainBound.Auto);
    }

    private static (double, double)? DomainSpecifiedWithoutData(AxisDomain definition, bool allowDataOverflow)
    {
        if (!allowDataOverflow || definition.Function is not null || definition.Min is null || definition.Max is null)
        {
            return null;
        }
        if (definition.Min.Value is { } min && definition.Max.Value is { } max && double.IsFinite(min) && double.IsFinite(max))
        {
            return (min, max);
        }
        return null;
    }

    private static (double, double) ExtendDomain((double Min, double Max) provided, (double Min, double Max) boundary, bool allowDataOverflow) =>
        allowDataOverflow ? provided : (Math.Min(provided.Min, boundary.Min), Math.Max(provided.Max, boundary.Max));

    /// <summary>recharts' <c>parseNumericalUserDomain</c>.</summary>
    private static (double, double)? ParseNumericalUserDomain(AxisDomain definition, (double Min, double Max)? dataDomain, bool allowDataOverflow)
    {
        if (!allowDataOverflow && dataDomain is null)
        {
            return null;
        }
        if (definition.Function is not null && dataDomain is { } dd)
        {
            try
            {
                var result = definition.Function(dd, allowDataOverflow);
                if (double.IsFinite(result.Min) && double.IsFinite(result.Max))
                {
                    return ExtendDomain(result, dd, allowDataOverflow);
                }
            }
            catch (ArithmeticException)
            {
                // A domain function that fails falls back to the data's domain, as in recharts.
            }
        }
        if (definition.Min is null || definition.Max is null)
        {
            return null;
        }
        double? Resolve(DomainBound bound, bool isMin)
        {
            var edge = dataDomain is { } d ? (isMin ? d.Min : d.Max) : (double?)null;
            if (bound.Keyword == DomainKeyword.Auto)
            {
                return dataDomain is { } d2 ? (isMin ? Math.Min(d2.Min, d2.Max) : Math.Max(d2.Min, d2.Max)) : null;
            }
            if (bound.Value is { } v)
            {
                return double.IsNaN(v) ? edge : v;
            }
            if (bound.Function is not null)
            {
                return edge is { } e ? bound.Function(e) : null;
            }
            if (bound.Keyword == DomainKeyword.DataMinMinus)
            {
                return dataDomain is { } d3 ? d3.Min - bound.Padding : null;
            }
            if (bound.Keyword == DomainKeyword.DataMaxPlus)
            {
                return dataDomain is { } d4 ? d4.Max + bound.Padding : null;
            }
            return edge;
        }
        var finalMin = Resolve(definition.Min, true);
        var finalMax = Resolve(definition.Max, false);
        if (finalMin is { } fmin && finalMax is { } fmax && double.IsFinite(fmin) && double.IsFinite(fmax))
        {
            return dataDomain is { } data ? ExtendDomain((fmin, fmax), data, allowDataOverflow) : (fmin, fmax);
        }
        return null;
    }

    /// <summary>The stacked series of the stacks on this (value) axis, keyed by stack id then series id.</summary>
    private Dictionary<string, double[][]>? StackGroups(AxisSettings axis, AxisSettings tooltipAxis)
    {
        var cacheKey = (axis.Kind, axis.Id);
        if (_stackCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }
        var stacked = ItemsOfAxis(axis).Where(i => i.Kind is SeriesKind.Area or SeriesKind.Bar or SeriesKind.RadialBar && i.StackId is not null).ToList();
        Dictionary<string, double[][]>? result = null;
        if (stacked.Count > 0)
        {
            // combineDisplayedStackedData: a row per category (by index, or by tooltip value when duplicates collapse).
            var rows = new List<Dictionary<string, object?>>();
            var rowByKey = new Dictionary<object, Dictionary<string, object?>>(DomainKeyComparer.Instance);
            foreach (var item in stacked)
            {
                for (var index = 0; index < _data.Count; index++)
                {
                    var entry = _data[index];
                    object key = tooltipAxis.DataKey is null || tooltipAxis.AllowDuplicatedCategory
                        ? index
                        : JsNumber.ToDisplayString(Get(entry, tooltipAxis.DataKey));
                    if (!rowByKey.TryGetValue(key, out var row))
                    {
                        row = [];
                        rowByKey[key] = row;
                        rows.Add(row);
                    }
                    row[item.Element.SeriesId] = Get(entry, item.DataKey) ?? 0d;
                }
            }
            result = [];
            foreach (var group in stacked.GroupBy(i => i.StackId!))
            {
                var ordered = _ctx.ReverseStackOrder ? group.Reverse().ToList() : group.ToList();
                var values = ordered.Select(i => (Func<object?, object?>)(row =>
                    row is Dictionary<string, object?> r && r.TryGetValue(i.Element.SeriesId, out var v) ? v : 0d)).ToList();
                var series = Stacker.Stack(rows.Cast<object?>().ToList(), values, _ctx.StackOffset);
                for (var s = 0; s < ordered.Count; s++)
                {
                    result[ordered[s].Element.SeriesId] = series[s];
                }
                result["group:" + group.Key] = series.SelectMany(x => x).ToArray();
            }
        }
        _stackCache[cacheKey] = result;
        return result;
    }

    private static (double, double)? DomainOfStackGroups(Dictionary<string, double[][]>? groups)
    {
        if (groups is null)
        {
            return null;
        }
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (var (_, points) in groups.Where(g => g.Key.StartsWith("group:", StringComparison.Ordinal)))
        {
            // getDomainOfStackGroups works per series: a series' whole extent counts only when it's finite.
            var flat = points.SelectMany(p => p).Where(v => !double.IsNaN(v)).ToList();
            if (flat.Count == 0)
            {
                continue;
            }
            var lo = flat.Min();
            var hi = flat.Max();
            if (double.IsFinite(lo) && double.IsFinite(hi))
            {
                min = Math.Min(min, lo);
                max = Math.Max(max, hi);
            }
        }
        var domain = (double.IsPositiveInfinity(min) ? 0 : min, double.IsNegativeInfinity(max) ? 0 : max);
        return domain is (0, 0) ? null : domain;
    }

    private (double, double)? DomainOfAppliedValues(AxisSettings axis, IReadOnlyList<ItemRef> items)
    {
        double? lower = null, upper = null;
        foreach (var entry in _data)
        {
            foreach (var item in items)
            {
                var value = Get(entry, axis.DataKey ?? item.DataKey);
                if (MakeDomain(value) is { } d)
                {
                    lower = lower is null ? Math.Min(d.Min, d.Max) : Math.Min(lower.Value, Math.Min(d.Min, d.Max));
                    upper = upper is null ? Math.Max(d.Min, d.Max) : Math.Max(upper.Value, Math.Max(d.Min, d.Max));
                }
            }
        }
        if (axis.DataKey is not null)
        {
            foreach (var entry in _data)
            {
                if (MakeDomain(Get(entry, axis.DataKey)) is { } d)
                {
                    lower = lower is null ? d.Min : Math.Min(lower.Value, d.Min);
                    upper = upper is null ? d.Max : Math.Max(upper.Value, d.Max);
                }
            }
        }
        return lower is { } l && upper is { } u && double.IsFinite(l) && double.IsFinite(u) ? (l, u) : null;
    }

    private static bool HasDuplicate(IReadOnlyList<object?> values)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return values.Any(v => !seen.Add(JsNumber.ToDisplayString(v)));
    }

    private ScaleType ChartRealScaleType(AxisSettings axis)
    {
        if (axis.Scale != ScaleType.Auto)
        {
            return axis.Scale;
        }
        var chart = _ctx.ChartKind;
        var hasBar = CartesianItems().Any(i => i.Kind == SeriesKind.Bar) || PolarItems().Any(i => i.Kind == SeriesKind.RadialBar);
        if (axis.Type == AxisType.Category && (chart is ChartKind.Line or ChartKind.Area || (chart == ChartKind.Composed && !hasBar)))
        {
            return ScaleType.Point;
        }
        return axis.Type == AxisType.Category ? ScaleType.Band : ScaleType.Linear;
    }

    /// <summary>The scale, domain and ticks of an axis whose range is known.</summary>
    private AxisModel ComputeAxis(AxisSettings axis, (double R0, double R1) range, AxisSettings tooltipAxis)
    {
        var model = new AxisModel { Settings = axis, IsCategorical = IsCategoricalAxis(_layout, axis.Kind) };
        var items = ItemsOfAxis(axis);
        var applied = AppliedValues(axis, items);
        var definition = DomainDefinition(axis);

        // selectNumericalDomain
        (double, double)? numericalDomain;
        var userDomain = DomainSpecifiedWithoutData(definition, axis.AllowDataOverflow);
        if (userDomain is not null)
        {
            numericalDomain = userDomain;
        }
        else
        {
            var includeStacks = !_ctx.IsPolar
                && ((_layout == ChartLayout.Vertical && axis.Kind == AxisKind.XAxis) || (_layout == ChartLayout.Horizontal && axis.Kind == AxisKind.YAxis));
            var stackDomain = includeStacks ? DomainOfStackGroups(StackGroups(axis, tooltipAxis)) : null;
            var dataItems = _ctx.IsPolar ? items : items.Where(i => i.StackId is null || i.Kind is SeriesKind.Line or SeriesKind.Radar or SeriesKind.Pie).ToList();
            var dataDomain = DomainOfAppliedValues(axis, dataItems);
            var merged = includeStacks ? MergeDomains(stackDomain, dataDomain) : MergeDomains(dataDomain);
            numericalDomain = ParseNumericalUserDomain(definition, merged, axis.AllowDataOverflow);
        }

        // combineAxisDomain
        IReadOnlyList<object?>? domain;
        if (_data.Count == 0 && numericalDomain is null)
        {
            domain = null;
        }
        else if (model.IsCategorical && axis.DataKey is null)
        {
            domain = Enumerable.Range(0, _data.Count).Select(i => (object?)(double)i).ToList();
        }
        else if (axis.Type == AxisType.Category)
        {
            var categorical = applied.Where(v => JsNumber.IsNumOrStr(v) || v is DateTime or DateTimeOffset or DateOnly).ToList();
            if (model.IsCategorical && (axis.DataKey is null || (axis.AllowDuplicatedCategory && HasDuplicate(categorical))))
            {
                domain = Enumerable.Range(0, applied.Count).Select(i => (object?)(double)i).ToList();
            }
            else if (axis.AllowDuplicatedCategory)
            {
                domain = categorical;
            }
            else
            {
                var seen = new HashSet<object>(DomainKeyComparer.Instance);
                domain = categorical.Where(v => seen.Add(DomainKeyComparer.Key(v))).ToList();
            }
        }
        else if (_ctx.StackOffset == StackOffset.Expand)
        {
            domain = [0d, 1d];
        }
        else
        {
            domain = numericalDomain is { } nd ? [nd.Item1, nd.Item2] : null;
        }

        var realScaleType = ChartRealScaleType(axis);
        model.RealScaleType = realScaleType;

        // combineNiceTicks
        IReadOnlyList<double>? niceTicks = null;
        var hasAutoKeyword = definition.Min?.Keyword == DomainKeyword.Auto || definition.Max?.Keyword == DomainKeyword.Auto;
        if (axis.NiceTicks != NiceTicks.None && IsWellFormedNumberDomain(domain) && axis.TickCount is { } tickCount && tickCount != 0)
        {
            var d0 = JsNumber.ToNumber(domain![0]);
            var d1 = JsNumber.ToNumber(domain[1]);
            if (axis.NiceTicks is NiceTicks.Snap125 or NiceTicks.Adaptive)
            {
                if (hasAutoKeyword)
                {
                    niceTicks = NiceTickValues.GetNiceTickValues(d0, d1, tickCount, axis.AllowDecimals, axis.NiceTicks);
                }
                else if (axis.Type == AxisType.Number)
                {
                    niceTicks = NiceTickValues.GetTickValuesFixedDomain(d0, d1, tickCount, axis.AllowDecimals, axis.NiceTicks);
                }
            }
            else if (realScaleType == ScaleType.Linear)
            {
                if (hasAutoKeyword)
                {
                    niceTicks = NiceTickValues.GetNiceTickValues(d0, d1, tickCount, axis.AllowDecimals, NiceTicks.Adaptive);
                }
                else if (axis.Type == AxisType.Number)
                {
                    niceTicks = NiceTickValues.GetTickValuesFixedDomain(d0, d1, tickCount, axis.AllowDecimals, NiceTicks.Adaptive);
                }
            }
        }
        model.NiceTicks = niceTicks;

        // combineAxisDomainWithNiceTicks
        if (axis.Kind != AxisKind.AngleAxis && axis.Type == AxisType.Number && IsWellFormedNumberDomain(domain) && niceTicks is { Count: > 0 })
        {
            domain = [Math.Min(JsNumber.ToNumber(domain![0]), niceTicks[0]), Math.Max(JsNumber.ToNumber(domain[1]), niceTicks[^1])];
        }

        // combineCheckedDomain
        if (domain is not null && realScaleType == ScaleType.Linear && !IsWellFormedNumberDomain(domain))
        {
            var numbers = domain.Where(v => JsNumber.IsNumeric(v) && double.IsFinite(JsNumber.ToNumber(v))).Select(JsNumber.ToNumber).ToList();
            domain = numbers.Count > 0 ? [numbers.Min(), numbers.Max()] : null;
        }
        model.Domain = domain;

        // combineAxisRangeWithReverse
        var finalRange = axis.Reversed ? (range.R1, range.R0) : range;
        model.Range = range;

        if (domain is not null)
        {
            model.Scale = realScaleType switch
            {
                ScaleType.Band => new BandScale(domain, finalRange.Item1, finalRange.Item2, isPoint: false),
                ScaleType.Point => new BandScale(domain, finalRange.Item1, finalRange.Item2, isPoint: true),
                _ => new LinearScale(domain, finalRange.Item1, finalRange.Item2),
            };
        }

        // combineCategoricalDomain and combineDuplicateDomain
        if (axis.DataKey is not null && model.IsCategorical && (axis.Type == AxisType.Number || axis.Scale != ScaleType.Auto))
        {
            model.CategoricalDomain = applied;
        }
        var allData = applied;
        if (axis.DataKey is not null && model.IsCategorical && axis.Type == AxisType.Category && axis.AllowDuplicatedCategory && HasDuplicate(allData))
        {
            model.DuplicateDomain = allData;
        }

        if (model.Scale is { } scale)
        {
            model.Ticks = AxisTicks(model, scale, finalRange, forTooltip: false);
            model.ItemTicks = ItemTicks(model, scale, finalRange);
        }
        return model;
    }

    private static double? Scaled(Scale scale, object? value) => scale.Map(value) is { } v && double.IsFinite(v) ? v : null;

    private static double BandOffset(AxisModel model, Scale scale, (double R0, double R1) range)
    {
        var bandwidth = scale.Bandwidth;
        var offset = model.Settings.Type == AxisType.Category && bandwidth is { } bw ? bw / 2 : 0;
        if (model.Settings.Kind == AxisKind.AngleAxis)
        {
            offset = JsNumber.Sign(range.R0 - range.R1) * 2 * offset;
        }
        return offset;
    }

    /// <summary>recharts' <c>combineAxisTicks</c> (and, for the tooltip, <c>combineTicksOfTooltipAxis</c>).</summary>
    private static IReadOnlyList<TickItem> AxisTicks(AxisModel model, Scale scale, (double R0, double R1) range, bool forTooltip)
    {
        var axis = model.Settings;
        var offset = BandOffset(model, scale, range);
        var result = new List<TickItem>();
        IReadOnlyList<object?>? ticksOrNice = forTooltip ? null : axis.Ticks ?? model.NiceTicks?.Cast<object?>().ToList();
        if (ticksOrNice is not null)
        {
            for (var i = 0; i < ticksOrNice.Count; i++)
            {
                var entry = ticksOrNice[i];
                object? content = model.DuplicateDomain is { } dup ? (double)IndexOf(dup, entry) : entry;
                if (Scaled(scale, content) is { } s)
                {
                    result.Add(new TickItem(s + offset, entry, i, offset));
                }
            }
            return result;
        }
        if (model.IsCategorical && model.CategoricalDomain is { } categorical)
        {
            for (var i = 0; i < categorical.Count; i++)
            {
                if (Scaled(scale, categorical[i]) is { } s)
                {
                    result.Add(new TickItem(s + offset, categorical[i], i, offset));
                }
            }
            return result;
        }
        if (!forTooltip && scale.Ticks(axis.TickCount) is { } numericTicks)
        {
            for (var i = 0; i < numericTicks.Count; i++)
            {
                if (Scaled(scale, numericTicks[i]) is { } s)
                {
                    result.Add(new TickItem(s + offset, numericTicks[i], i, offset));
                }
            }
            return result;
        }
        var domain = scale.Domain;
        for (var i = 0; i < domain.Count; i++)
        {
            if (Scaled(scale, domain[i]) is { } s)
            {
                var value = model.DuplicateDomain is { } dup && JsNumber.ToNumber(domain[i]) is var idx && idx >= 0 && idx < dup.Count
                    ? dup[(int)idx]
                    : domain[i];
                result.Add(new TickItem(s + offset, value, i, offset));
            }
        }
        return result;
    }

    private static int IndexOf(IReadOnlyList<object?> list, object? value)
    {
        var key = DomainKeyComparer.Key(value);
        for (var i = 0; i < list.Count; i++)
        {
            if (DomainKeyComparer.Instance.Equals(DomainKeyComparer.Key(list[i]), key))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>recharts' <c>combineGraphicalItemTicks</c>: no band offset.</summary>
    private static IReadOnlyList<TickItem>? ItemTicks(AxisModel model, Scale scale, (double R0, double R1) range)
    {
        if (range.R0 == range.R1)
        {
            return null;
        }
        var result = new List<TickItem>();
        if (model.IsCategorical && model.CategoricalDomain is { } categorical)
        {
            for (var i = 0; i < categorical.Count; i++)
            {
                if (Scaled(scale, categorical[i]) is { } s)
                {
                    result.Add(new TickItem(s, categorical[i], i, 0));
                }
            }
            return result;
        }
        if (scale.Ticks(model.Settings.TickCount) is { } numericTicks)
        {
            for (var i = 0; i < numericTicks.Count; i++)
            {
                if (Scaled(scale, numericTicks[i]) is { } s)
                {
                    result.Add(new TickItem(s, numericTicks[i], i, 0));
                }
            }
            return result;
        }
        var domain = scale.Domain;
        for (var i = 0; i < domain.Count; i++)
        {
            if (Scaled(scale, domain[i]) is { } s)
            {
                result.Add(new TickItem(s, domain[i], i, 0));
            }
        }
        return result;
    }

    /// <summary>recharts' <c>getBandSizeOfAxis</c>.</summary>
    private static double? BandSizeOfAxis(AxisModel? axis, IReadOnlyList<TickItem>? ticks, bool isBar = false)
    {
        if (axis?.Scale?.Bandwidth is { } bandwidth && (!isBar || bandwidth > 0))
        {
            return bandwidth;
        }
        if (axis is not null && ticks is { Count: >= 2 })
        {
            var ordered = ticks.OrderBy(t => t.Coordinate).ToList();
            var bandSize = double.PositiveInfinity;
            for (var i = 1; i < ordered.Count; i++)
            {
                bandSize = Math.Min(ordered[i].Coordinate - ordered[i - 1].Coordinate, bandSize);
            }
            return double.IsPositiveInfinity(bandSize) ? 0 : bandSize;
        }
        return isBar ? null : 0;
    }

    private double CalculatedPadding(AxisSettings axis, IReadOnlyList<object?> applied, AxisPaddingKeyword keyword)
    {
        if (axis.Type != AxisType.Number)
        {
            return 0;
        }
        var sorted = applied.Select(MakeNumber).Where(n => n is not null).Select(n => n!.Value).OrderBy(n => n).ToList();
        if (sorted.Count == 0)
        {
            return 0;
        }
        var diff = sorted[^1] - sorted[0];
        if (diff == 0)
        {
            return 0;
        }
        var smallest = double.PositiveInfinity;
        for (var i = 0; i < sorted.Count - 1; i++)
        {
            smallest = Math.Min(smallest, sorted[i + 1] - sorted[i]);
        }
        var percent = smallest / diff;
        if (!double.IsFinite(percent))
        {
            return 0;
        }
        var rangeWidth = _layout == ChartLayout.Vertical ? _offset.Height : _offset.Width;
        if (keyword == AxisPaddingKeyword.Gap)
        {
            return percent * rangeWidth / 2;
        }
        if (keyword == AxisPaddingKeyword.NoGap)
        {
            var gap = _ctx.BarCategoryGap.Resolve(percent * rangeWidth);
            var halfBand = percent * rangeWidth / 2;
            return halfBand - gap - (halfBand - gap) / rangeWidth * gap;
        }
        return 0;
    }

    private (double Start, double End) AxisPaddingPixels(AxisSettings axis)
    {
        if (axis.Padding.Keyword is { } keyword)
        {
            var calculated = CalculatedPadding(axis, AppliedValues(axis, ItemsOfAxis(axis)), keyword);
            return (calculated, calculated);
        }
        return (axis.Padding.Start, axis.Padding.End);
    }
}
