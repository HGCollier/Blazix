using Blazix.Charts.Core;

namespace Blazix.Charts.Engine;

internal sealed partial class ModelBuilder
{
    private AxisKind TooltipAxisKind => _layout switch
    {
        ChartLayout.Horizontal => AxisKind.XAxis,
        ChartLayout.Vertical => AxisKind.YAxis,
        ChartLayout.Centric => AxisKind.AngleAxis,
        _ => AxisKind.RadiusAxis,
    };

    private string TooltipAxisId => _ctx.All<Tooltip>().FirstOrDefault()?.AxisId ?? "0";

    private void BuildCartesian(ChartModel model)
    {
        var items = CartesianItems().ToList();
        var xIds = _xAxes.Select(a => a.Id).Concat(items.Select(i => i.XAxisId)).Append("0").Distinct().ToList();
        var yIds = _yAxes.Select(a => a.Id).Concat(items.Select(i => i.YAxisId)).Append("0").Distinct().ToList();
        var tooltipAxisSettings = _layout == ChartLayout.Vertical ? YAxisSettings(TooltipAxisId) : XAxisSettings(TooltipAxisId);

        foreach (var id in xIds)
        {
            var settings = XAxisSettings(id);
            var (start, end) = AxisPaddingPixels(settings);
            var axis = ComputeAxis(settings, (_offset.Left + start, _offset.Left + _offset.Width - end), tooltipAxisSettings);
            axis.Width = _offset.Width;
            axis.Height = settings.Height;
            model.Axes[(AxisKind.XAxis, id)] = axis;
        }
        foreach (var id in yIds)
        {
            var settings = YAxisSettings(id);
            var (start, end) = AxisPaddingPixels(settings);
            var range = _layout == ChartLayout.Horizontal
                ? (_offset.Top + _offset.Height - end, _offset.Top + start)
                : (_offset.Top + start, _offset.Top + _offset.Height - end);
            var axis = ComputeAxis(settings, range, tooltipAxisSettings);
            axis.Width = settings.Width;
            axis.Height = _offset.Height;
            model.Axes[(AxisKind.YAxis, id)] = axis;
        }
        PositionCartesianAxes(model);

        foreach (var item in items)
        {
            var xAxis = model.Axis(AxisKind.XAxis, item.XAxisId);
            var yAxis = model.Axis(AxisKind.YAxis, item.YAxisId);
            if (xAxis?.Scale is null || yAxis?.Scale is null)
            {
                continue;
            }
            switch (item.Element)
            {
                case Area area when _ctx.ChartKind is ChartKind.Area or ChartKind.Composed:
                    if (ComputeArea(area, item, xAxis, yAxis, tooltipAxisSettings) is { } areaGeometry)
                    {
                        model.Areas.Add(areaGeometry);
                    }
                    break;
                case Line line:
                    if (ComputeLine(line, item, xAxis, yAxis) is { } lineGeometry)
                    {
                        model.Lines.Add(lineGeometry);
                    }
                    break;
                case Bar bar:
                    if (ComputeBar(bar, item, xAxis, yAxis, items, tooltipAxisSettings) is { } barGeometry)
                    {
                        model.Bars.Add(barGeometry);
                    }
                    break;
            }
        }

        var tooltipAxis = model.Axis(TooltipAxisKind, TooltipAxisId);
        model.TooltipAxis = tooltipAxis;
        if (tooltipAxis?.Scale is { } tooltipScale && tooltipAxis.Range is { } tooltipRange)
        {
            var reversed = tooltipAxis.Settings.Reversed ? (tooltipRange.R1, tooltipRange.R0) : tooltipRange;
            model.TooltipTicks = AxisTicks(tooltipAxis, tooltipScale, reversed, forTooltip: true);
            model.TooltipAxisBandSize = BandSizeOfAxis(tooltipAxis, model.TooltipTicks);
        }
        AddCartesianTooltipSources(model, items);
    }

    private void PositionCartesianAxes(ChartModel model)
    {
        foreach (var group in _xAxes.GroupBy(a => (a.Side, a.Mirror)))
        {
            double? position = null;
            foreach (var axis in group.OrderBy(a => a.Id, StringComparer.Ordinal))
            {
                position ??= axis.Side == AxisSide.Top ? _offset.Top : _ctx.Height - _offset.Bottom;
                var needSpace = (axis.Side == AxisSide.Top && !axis.Mirror) || (axis.Side == AxisSide.Bottom && axis.Mirror);
                if (model.Axis(AxisKind.XAxis, axis.Id) is { } m)
                {
                    m.X = _offset.Left;
                    m.Y = position.Value - (needSpace ? 1 : 0) * axis.Height;
                }
                position += (needSpace ? -1 : 1) * axis.Height;
            }
        }
        foreach (var group in _yAxes.GroupBy(a => (a.Side, a.Mirror)))
        {
            double? position = null;
            foreach (var axis in group.OrderBy(a => a.Id, StringComparer.Ordinal))
            {
                position ??= axis.Side == AxisSide.Left ? _offset.Left : _ctx.Width - _offset.Right;
                var needSpace = (axis.Side == AxisSide.Left && !axis.Mirror) || (axis.Side == AxisSide.Right && axis.Mirror);
                if (model.Axis(AxisKind.YAxis, axis.Id) is { } m)
                {
                    m.X = position.Value - (needSpace ? 1 : 0) * axis.Width;
                    m.Y = _offset.Top;
                }
                position += (needSpace ? -1 : 1) * axis.Width;
            }
        }
    }

    /// <summary>recharts' <c>getCateCoordinateOfLine</c>.</summary>
    private double? CateCoordinateOfLine(AxisModel axis, IReadOnlyList<TickItem>? ticks, double bandSize, object? entry, int index, DataKey? dataKey)
    {
        var settings = axis.Settings;
        if (settings.Type == AxisType.Category)
        {
            if (!settings.AllowDuplicatedCategory && settings.DataKey is not null && Get(entry, settings.DataKey) is { } value)
            {
                var key = DomainKeyComparer.Key(value);
                var matched = ticks?.FirstOrDefault(t => DomainKeyComparer.Instance.Equals(DomainKeyComparer.Key(t.Value), key));
                if (matched is not null)
                {
                    return matched.Coordinate + bandSize / 2;
                }
            }
            return ticks is not null && index < ticks.Count ? ticks[index].Coordinate + bandSize / 2 : null;
        }
        var scaled = axis.Scale!.Map(Get(entry, dataKey ?? settings.DataKey));
        return scaled is { } s && !double.IsNaN(s) ? s : null;
    }

    /// <summary>recharts' <c>getCateCoordinateOfBar</c>.</summary>
    private double? CateCoordinateOfBar(AxisModel axis, IReadOnlyList<TickItem> ticks, double offset, double bandSize, object? entry, int index)
    {
        if (axis.Settings.Type == AxisType.Category)
        {
            return index < ticks.Count ? ticks[index].Coordinate + offset : null;
        }
        var domain = axis.Scale!.Domain;
        var value = Get(entry, axis.Settings.DataKey) ?? (index < domain.Count ? domain[index] : null);
        if (value is null)
        {
            return null;
        }
        return axis.Scale.Map(value) is { } scaled && !double.IsNaN(scaled) ? scaled - bandSize / 2 + offset : null;
    }

    /// <summary>recharts' <c>getBaseValueOfBar</c>.</summary>
    private static object? BaseValueOfBar(AxisModel numericAxis)
    {
        var domain = numericAxis.Scale!.Domain;
        if (numericAxis.Settings.Type == AxisType.Number)
        {
            var a = JsNumber.ToNumber(domain[0]);
            var b = JsNumber.ToNumber(domain[^1]);
            var min = Math.Min(a, b);
            var max = Math.Max(a, b);
            if (min <= 0 && max >= 0)
            {
                return 0d;
            }
            return max < 0 ? max : min;
        }
        return domain.Count > 0 ? domain[0] : null;
    }

    private double[][]? StackedSeries(SeriesBase element, AxisSettings valueAxis, AxisSettings tooltipAxis) =>
        StackGroups(valueAxis, tooltipAxis) is { } groups && groups.TryGetValue(element.SeriesId, out var series) ? series : null;

    private AreaGeometry? ComputeArea(Area area, ItemRef item, AxisModel xAxis, AxisModel yAxis, AxisSettings tooltipAxis)
    {
        if (xAxis.ItemTicks is not { Count: > 0 } xTicks || yAxis.ItemTicks is not { Count: > 0 } yTicks)
        {
            return null;
        }
        var horizontal = _layout == ChartLayout.Horizontal;
        var bandSize = IsCategoricalAxis(_layout, AxisKind.XAxis) ? BandSizeOfAxis(xAxis, xTicks) ?? 0 : BandSizeOfAxis(yAxis, yTicks) ?? 0;
        var valueAxis = horizontal ? yAxis : xAxis;
        var stacked = area.StackId is not null ? StackedSeries(area, valueAxis.Settings, tooltipAxis) : null;

        // getBaseValue
        double baseValue;
        var requested = area.BaseValue ?? _ctx.BaseValue;
        var domain = valueAxis.Scale!.Domain;
        if (requested?.Value is { } fixedValue && !double.IsNaN(fixedValue))
        {
            baseValue = fixedValue;
        }
        else if (valueAxis.Settings.Type == AxisType.Number)
        {
            var d0 = JsNumber.ToNumber(domain[0]);
            var d1 = JsNumber.ToNumber(domain[^1]);
            var domainMax = Math.Max(d0, d1);
            var domainMin = Math.Min(d0, d1);
            baseValue = requested?.Keyword switch
            {
                AreaBaseKeyword.DataMin => domainMin,
                AreaBaseKeyword.DataMax => domainMax,
                _ => domainMax < 0 ? domainMax : Math.Max(domainMin, 0),
            };
        }
        else
        {
            baseValue = JsNumber.ToNumber(requested?.Keyword == AreaBaseKeyword.DataMax ? domain[^1] : domain[0]);
        }

        var isRange = false;
        var points = new List<AreaPoint>();
        for (var index = 0; index < _data.Count; index++)
        {
            var entry = _data[index];
            object? valueArray;
            double? value1;
            double? value0;
            if (stacked is not null)
            {
                var pair = index < stacked.Length ? stacked[index] : null;
                valueArray = pair is null ? null : new object?[] { pair[0], pair[1] };
                value0 = pair?[0];
                value1 = pair?[1];
                if (value1 is { } v && double.IsNaN(v))
                {
                    value1 = null;
                }
            }
            else
            {
                var raw = Get(entry, item.DataKey);
                if (DataAccess.IsArray(raw))
                {
                    var arr = DataAccess.Items(raw);
                    valueArray = raw;
                    value0 = arr.Count > 0 && arr[0] is { } a ? JsNumber.ToNumber(a) : null;
                    value1 = arr.Count > 1 && arr[1] is { } b ? JsNumber.ToNumber(b) : null;
                    isRange = true;
                }
                else
                {
                    valueArray = new[] { baseValue, raw };
                    value0 = baseValue;
                    value1 = raw is null ? null : JsNumber.ToNumber(raw);
                }
            }
            var isBreakPoint = value1 is null || (stacked is not null && !area.ConnectNulls && Get(entry, item.DataKey) is null);
            points.Add(horizontal
                ? new AreaPoint
                {
                    X = CateCoordinateOfLine(xAxis, xTicks, bandSize, entry, index, null),
                    Y = isBreakPoint ? null : yAxis.Scale!.Map(value1),
                    Value = valueArray,
                    Payload = entry,
                }
                : new AreaPoint
                {
                    X = isBreakPoint ? null : xAxis.Scale!.Map(value1),
                    Y = CateCoordinateOfLine(yAxis, yTicks, bandSize, entry, index, null),
                    Value = valueArray,
                    Payload = entry,
                });
            _ = value0;
        }

        if (stacked is not null || isRange)
        {
            var baseLine = points.Select(p =>
            {
                double? low = DataAccess.IsArray(p.Value) && DataAccess.Items(p.Value) is { Count: > 0 } items && items[0] is { } l
                    ? JsNumber.ToNumber(l)
                    : null;
                return horizontal
                    ? new AreaPoint { X = p.X, Y = low is not null && p.Y is not null ? yAxis.Scale!.Map(low) : null, Payload = p.Payload }
                    : new AreaPoint { X = low is not null ? xAxis.Scale!.Map(low) : null, Y = p.Y, Payload = p.Payload };
            }).ToList();
            return new AreaGeometry { Element = area, Points = points, BaseLine = baseLine, IsRange = isRange };
        }
        var baseLineValue = horizontal ? yAxis.Scale!.Map(baseValue) : xAxis.Scale!.Map(baseValue);
        return new AreaGeometry { Element = area, Points = points, BaseLineValue = baseLineValue ?? 0, IsRange = false };
    }

    private LineGeometry? ComputeLine(Line line, ItemRef item, AxisModel xAxis, AxisModel yAxis)
    {
        if (xAxis.ItemTicks is not { } xTicks || yAxis.ItemTicks is not { } yTicks)
        {
            return null;
        }
        var bandSize = IsCategoricalAxis(_layout, AxisKind.XAxis) ? BandSizeOfAxis(xAxis, xTicks) ?? 0 : BandSizeOfAxis(yAxis, yTicks) ?? 0;
        var points = new List<AreaPoint>();
        for (var index = 0; index < _data.Count; index++)
        {
            var entry = _data[index];
            var value = Get(entry, item.DataKey);
            if (_layout == ChartLayout.Horizontal)
            {
                points.Add(new AreaPoint
                {
                    X = CateCoordinateOfLine(xAxis, xTicks, bandSize, entry, index, null),
                    Y = value is null ? null : yAxis.Scale!.Map(value),
                    Value = value,
                    Payload = entry,
                });
            }
            else
            {
                var x = value is null ? null : xAxis.Scale!.Map(value);
                var y = CateCoordinateOfLine(yAxis, yTicks, bandSize, entry, index, null);
                if (x is null || y is null)
                {
                    continue;
                }
                points.Add(new AreaPoint { X = x, Y = y, Value = value, Payload = entry });
            }
        }
        return new LineGeometry { Element = line, Points = points };
    }

    private BarGeometry? ComputeBar(Bar bar, ItemRef item, AxisModel xAxis, AxisModel yAxis, IReadOnlyList<ItemRef> allItems, AxisSettings tooltipAxis)
    {
        var horizontal = _layout == ChartLayout.Horizontal;
        var cateAxis = horizontal ? xAxis : yAxis;
        var numericAxis = horizontal ? yAxis : xAxis;
        if (xAxis.ItemTicks is not { } xTicks || yAxis.ItemTicks is not { } yTicks || cateAxis.ItemTicks is not { } cateTicks)
        {
            return null;
        }

        // selectAllVisibleBars + combineBarSizeList
        var visibleBars = allItems.Where(i => i.Kind == SeriesKind.Bar && !i.Hide
            && (horizontal ? i.XAxisId == item.XAxisId : i.YAxisId == item.YAxisId)).ToList();
        var axisSize = horizontal ? xAxis.Width : yAxis.Height;
        var sizeList = BarSizeList(visibleBars, axisSize);

        var bandSize = BandSizeOfAxis(cateAxis, cateTicks);
        var barBandSize = BandSizeOfAxis(cateAxis, cateTicks, isBar: true) ?? bar.MaxBarSize ?? _ctx.MaxBarSize ?? 0;
        var positions = AllBarPositions(sizeList, _ctx.MaxBarSize, barBandSize, bandSize, bar.MaxBarSize);
        var position = positions?.FirstOrDefault(p => p.StackId == item.StackId && item.DataKey is not null && p.DataKeys.Contains(item.DataKey));
        if (position is null || bandSize is null)
        {
            return null;
        }

        var stacked = item.StackId is not null ? StackedSeries(bar, numericAxis.Settings, tooltipAxis) : null;
        var numericDomain = numericAxis.Scale!.Domain;
        var baseValue = BaseValueOfBar(numericAxis);
        var stackedBarStart = numericAxis.Scale.Map(baseValue) ?? 0;
        var cells = bar.Cells;
        var rects = new List<BarRect>();
        for (var index = 0; index < _data.Count; index++)
        {
            var entry = _data[index];
            double? v0, v1;
            object? rawValue;
            if (stacked is not null)
            {
                if (index >= stacked.Length)
                {
                    continue;
                }
                var (t0, t1) = TruncateByDomain(stacked[index], numericDomain);
                v0 = t0;
                v1 = t1;
                rawValue = new object?[] { t0, t1 };
            }
            else
            {
                rawValue = Get(entry, item.DataKey);
                if (DataAccess.IsArray(rawValue))
                {
                    var arr = DataAccess.Items(rawValue);
                    v0 = arr.Count > 0 && arr[0] is not null ? JsNumber.ToNumber(arr[0]) : null;
                    v1 = arr.Count > 1 && arr[1] is not null ? JsNumber.ToNumber(arr[1]) : null;
                }
                else
                {
                    v0 = JsNumber.ToNumber(baseValue);
                    v1 = rawValue is null ? null : JsNumber.ToNumber(rawValue);
                }
            }
            var minPointSize = bar.MinPointSize;
            double? x, y, width, height;
            (double, double, double, double) background;
            if (horizontal)
            {
                var baseScaled = yAxis.Scale!.Map(v0);
                var currentScaled = yAxis.Scale.Map(v1);
                if (baseScaled is null || currentScaled is null)
                {
                    continue;
                }
                x = CateCoordinateOfBar(xAxis, xTicks, position.Offset, bandSize.Value, entry, index);
                y = currentScaled;
                width = position.Size;
                var computedHeight = baseScaled.Value - currentScaled.Value;
                height = double.IsNaN(computedHeight) ? 0 : computedHeight;
                background = (x ?? 0, _offset.Top, width.Value, _offset.Height);
                if (Math.Abs(minPointSize) > 0 && Math.Abs(height.Value) < Math.Abs(minPointSize))
                {
                    var delta = JsNumber.Sign(height.Value != 0 ? height.Value : minPointSize) * (Math.Abs(minPointSize) - Math.Abs(height.Value));
                    y -= delta;
                    height += delta;
                }
            }
            else
            {
                var baseScaled = xAxis.Scale!.Map(v0);
                var currentScaled = xAxis.Scale.Map(v1);
                if (baseScaled is null || currentScaled is null)
                {
                    continue;
                }
                x = baseScaled;
                y = CateCoordinateOfBar(yAxis, yTicks, position.Offset, bandSize.Value, entry, index);
                width = currentScaled.Value - baseScaled.Value;
                height = position.Size;
                background = (_offset.Left, y ?? 0, _offset.Width, height.Value);
                if (Math.Abs(minPointSize) > 0 && Math.Abs(width.Value) < Math.Abs(minPointSize))
                {
                    var delta = JsNumber.Sign(width.Value != 0 ? width.Value : minPointSize) * (Math.Abs(minPointSize) - Math.Abs(width.Value));
                    width += delta;
                }
            }
            if (x is null || y is null || width is null || height is null || (bar.Shape is null && (width == 0 || height == 0)))
            {
                continue;
            }
            var cell = index < cells.Count ? cells[index] : null;
            rects.Add(new BarRect
            {
                X = x.Value,
                Y = y.Value,
                Width = width.Value,
                Height = height.Value,
                StackedBarStart = stackedBarStart,
                Value = stacked is not null ? rawValue : v1,
                Payload = entry,
                Background = background,
                TooltipPosition = new ChartPoint(x.Value + width.Value / 2, y.Value + height.Value / 2),
                OriginalDataIndex = index,
                Cell = cell,
                Fill = cell?.Fill ?? (Get(entry, FillKey) as string),
            });
        }
        return new BarGeometry
        {
            Element = bar,
            Rects = rects,
            ParentViewBox = (0, 0, _ctx.Width, _ctx.Height),
        };
    }

    private static readonly DataKey FillKey = new("fill", null);

    private static (double, double) TruncateByDomain(double[] value, IReadOnlyList<object?> domain)
    {
        if (domain.Count != 2 || !JsNumber.IsNumber(domain[0]) || !JsNumber.IsNumber(domain[1]))
        {
            return (value[0], value[1]);
        }
        var d0 = JsNumber.ToNumber(domain[0]);
        var d1 = JsNumber.ToNumber(domain[1]);
        var min = Math.Min(d0, d1);
        var max = Math.Max(d0, d1);
        var r0 = double.IsNaN(value[0]) || value[0] < min ? min : value[0];
        var r1 = double.IsNaN(value[1]) || value[1] > max ? max : value[1];
        if (r0 > max)
        {
            r0 = max;
        }
        if (r1 < min)
        {
            r1 = min;
        }
        return (r0, r1);
    }

    private sealed record BarCategory(string? StackId, List<DataKey> DataKeys, double? BarSize);

    private sealed record BarPosition(string? StackId, List<DataKey> DataKeys, double Offset, double Size);

    private List<BarCategory> BarSizeList(IReadOnlyList<ItemRef> bars, double? totalSize)
    {
        double? BarSizeOf(Length? self)
        {
            var size = self ?? _ctx.BarSize;
            return size is { } s ? s.Resolve(totalSize ?? 0) : null;
        }
        var stacked = bars.Where(b => b.StackId is not null).GroupBy(b => b.StackId!)
            .Select(g => new BarCategory(g.Key, g.Select(b => b.DataKey).Where(k => k is not null).Select(k => k!).ToList(), BarSizeOf(g.First().BarSize)));
        var unstacked = bars.Where(b => b.StackId is null)
            .Select(b => new BarCategory(null, b.DataKey is null ? [] : [b.DataKey], BarSizeOf(b.BarSize)));
        return stacked.Concat(unstacked).ToList();
    }

    /// <summary>recharts' <c>combineAllBarPositions</c> and <c>getBarPositions</c>.</summary>
    private List<BarPosition>? AllBarPositions(List<BarCategory> sizeList, double? globalMaxBarSize, double barBandSize, double? bandSize, double? childMaxBarSize)
    {
        var maxBarSize = childMaxBarSize ?? globalMaxBarSize;
        var differs = barBandSize != bandSize;
        var size = differs ? barBandSize : bandSize ?? 0;
        var len = sizeList.Count;
        if (len < 1)
        {
            return null;
        }
        var realBarGap = _ctx.BarGap.Resolve(size, 0, true);
        var result = new List<BarPosition>();
        if (sizeList[0].BarSize is { } first && double.IsFinite(first))
        {
            var useFull = false;
            var fullBarSize = size / len;
            var sum = sizeList.Sum(e => e.BarSize ?? 0);
            sum += (len - 1) * realBarGap;
            if (sum >= size)
            {
                sum -= (len - 1) * realBarGap;
                realBarGap = 0;
            }
            if (sum >= size && fullBarSize > 0)
            {
                useFull = true;
                fullBarSize *= 0.9;
                sum = len * fullBarSize;
            }
            var offset = (int)((size - sum) / 2);
            double prevOffset = offset - realBarGap, prevSize = 0;
            foreach (var entry in sizeList)
            {
                var newOffset = prevOffset + prevSize + realBarGap;
                var newSize = useFull ? fullBarSize : entry.BarSize ?? 0;
                result.Add(new BarPosition(entry.StackId, entry.DataKeys, newOffset, newSize));
                prevOffset = newOffset;
                prevSize = newSize;
            }
        }
        else
        {
            var offset = _ctx.BarCategoryGap.Resolve(size, 0, true);
            if (size - 2 * offset - (len - 1) * realBarGap <= 0)
            {
                realBarGap = 0;
            }
            var originalSize = (size - 2 * offset - (len - 1) * realBarGap) / len;
            if (originalSize > 1)
            {
                originalSize = (int)originalSize;
            }
            var barSize = maxBarSize is { } max && double.IsFinite(max) ? Math.Min(originalSize, max) : originalSize;
            for (var i = 0; i < len; i++)
            {
                result.Add(new BarPosition(sizeList[i].StackId, sizeList[i].DataKeys,
                    offset + (originalSize + realBarGap) * i + (originalSize - barSize) / 2, barSize));
            }
        }
        if (differs)
        {
            result = result.Select(p => p with { Offset = p.Offset - barBandSize / 2 }).ToList();
        }
        return result;
    }

    private void AddCartesianTooltipSources(ChartModel model, IReadOnlyList<ItemRef> items)
    {
        foreach (var item in items)
        {
            var element = item.Element;
            string? color = element switch
            {
                Area a => LegendColor(a.Stroke ?? "#3182bd", a.Fill ?? "#3182bd"),
                Line l => l.Stroke ?? "#3182bd",
                Bar b => b.Fill,
                _ => null,
            };
            var defaultFill = element switch
            {
                Area a => a.Fill ?? "#3182bd",
                Line l => l.Fill ?? "#fff",
                _ => element.Fill,
            };
            var defaultStroke = element switch
            {
                Area a => a.Stroke ?? "#3182bd",
                Line l => l.Stroke ?? "#3182bd",
                _ => element.Stroke,
            };
            model.TooltipSources.Add(new TooltipSource
            {
                Element = element,
                Kind = item.Kind,
                DataKey = item.DataKey,
                Name = TooltipName(element.Name, item.DataKey),
                Color = color,
                Fill = defaultFill,
                Stroke = defaultStroke,
                Unit = element.Unit,
                Type = element.TooltipType,
            });
        }
    }

    private static string? LegendColor(string? stroke, string? fill) => stroke is not null && stroke != "none" ? stroke : fill;

    /// <summary>recharts' <c>getTooltipNameProp</c>: the name, else a string data key.</summary>
    private static string? TooltipName(string? name, DataKey? dataKey) =>
        !string.IsNullOrEmpty(name) ? name : dataKey?.Name;

    private void BuildLegendPayload(ChartModel model)
    {
        foreach (var element in _ctx.All<SeriesBase>())
        {
            var dataKey = DataKey.Of(element.DataKey, element.DataKeySelector);
            switch (element)
            {
                case Area a:
                    model.LegendPayload.Add(new LegendPayloadEntry
                    {
                        Inactive = a.Hide, DataKey = a.DataKey, Type = a.LegendType ?? LegendType.Line,
                        Color = LegendColor(a.Stroke ?? "#3182bd", a.Fill ?? "#3182bd"), Value = TooltipName(a.Name, dataKey),
                        StrokeDasharray = a.StrokeDasharray,
                    });
                    break;
                case Line l:
                    model.LegendPayload.Add(new LegendPayloadEntry
                    {
                        Inactive = l.Hide, DataKey = l.DataKey, Type = l.LegendType ?? LegendType.Line, Color = l.Stroke ?? "#3182bd",
                        Value = TooltipName(l.Name, dataKey), StrokeDasharray = l.StrokeDasharray,
                    });
                    break;
                case Bar b:
                    model.LegendPayload.Add(new LegendPayloadEntry
                    {
                        Inactive = b.Hide, DataKey = b.DataKey, Type = b.LegendType ?? LegendType.Rect, Color = b.Fill,
                        Value = TooltipName(b.Name, dataKey), StrokeDasharray = b.StrokeDasharray,
                    });
                    break;
                case Radar r:
                    model.LegendPayload.Add(new LegendPayloadEntry
                    {
                        Inactive = r.Hide, DataKey = r.DataKey, Type = r.LegendType ?? LegendType.Rect,
                        Color = LegendColor(r.Stroke, r.Fill), Value = TooltipName(r.Name, dataKey),
                    });
                    break;
                case PieBase p:
                {
                    var pieData = p.PieData;
                    var nameKey = new DataKey(p.NameKey, null);
                    for (var i = 0; i < pieData.Count; i++)
                    {
                        var entry = pieData.Items[i];
                        var name = pieData.Get(entry, nameKey) ?? p.Name;
                        var color = (i < p.Cells.Count ? p.Cells[i].Fill : null) ?? pieData.Get(entry, FillKey) as string ?? p.Fill ?? "#808080";
                        model.LegendPayload.Add(new LegendPayloadEntry
                        {
                            Value = name is null ? dataKey?.Name : JsNumber.ToDisplayString(name),
                            Color = color, Payload = entry, Type = p.LegendType ?? LegendType.Rect, PayloadAccessor = pieData.Accessor,
                        });
                    }
                    break;
                }
                case RadialBar rb:
                    if (model.RadialBars.Count == 0 || model.RadialBars[0].Element == rb)
                    {
                        foreach (var entry in _data)
                        {
                            model.LegendPayload.Add(new LegendPayloadEntry
                            {
                                Type = rb.LegendType ?? LegendType.Rect,
                                Value = Get(entry, new DataKey("name", null)) is { } n ? JsNumber.ToDisplayString(n) : null,
                                Color = Get(entry, FillKey) as string, Payload = entry, PayloadAccessor = _ctx.Data.Accessor,
                            });
                        }
                    }
                    break;
            }
        }
        var legend = _ctx.All<Legend>().FirstOrDefault();
        if (legend?.ItemSorter is { } sorter)
        {
            var sorted = LodashSort.SortBy(model.LegendPayload, sorter);
            model.LegendPayload.Clear();
            model.LegendPayload.AddRange(sorted);
        }
    }
}

/// <summary>lodash's <c>sortBy</c>: stable, ascending, with null and NaN last.</summary>
internal static class LodashSort
{
    public static List<T> SortBy<T>(IEnumerable<T> items, Func<T, object?> key) =>
        items.Select((item, index) => (item, index, key: key(item)))
            .OrderBy(x => x.key, Comparer)
            .ThenBy(x => x.index)
            .Select(x => x.item)
            .ToList();

    private static readonly IComparer<object?> Comparer = Comparer<object?>.Create(Compare);

    private static int Compare(object? a, object? b)
    {
        static int Rank(object? v) => v is null || (JsNumber.IsNumeric(v) && double.IsNaN(JsNumber.ToNumber(v))) ? 1 : 0;
        var ra = Rank(a);
        var rb = Rank(b);
        if (ra != 0 || rb != 0)
        {
            return ra.CompareTo(rb);
        }
        if (JsNumber.IsNumeric(a) && JsNumber.IsNumeric(b))
        {
            return JsNumber.ToNumber(a).CompareTo(JsNumber.ToNumber(b));
        }
        return string.CompareOrdinal(JsNumber.ToDisplayString(a), JsNumber.ToDisplayString(b));
    }
}
