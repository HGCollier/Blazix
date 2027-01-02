using Blazix.Charts.Core;

namespace Blazix.Charts.Engine;

internal sealed partial class ModelBuilder
{
    private AxisSettings AngleAxisSettings(string id)
    {
        var axis = _ctx.All<PolarAngleAxis>().FirstOrDefault(a => a.AngleAxisId == id);
        var categorical = IsCategoricalAxis(_layout, AxisKind.AngleAxis);
        if (axis is null)
        {
            return new AxisSettings
            {
                Kind = AxisKind.AngleAxis, Id = id, Type = categorical ? AxisType.Category : AxisType.Number,
                AllowDecimals = false, AllowDuplicatedCategory = false, TickCount = null,
            };
        }
        return new AxisSettings
        {
            Kind = AxisKind.AngleAxis,
            Id = id,
            DataKey = DataKey.Of(axis.DataKey, axis.DataKeySelector),
            Type = axis.Type == AxisType.Auto ? categorical ? AxisType.Category : AxisType.Number : axis.Type,
            Scale = axis.Scale,
            Domain = axis.Domain,
            AllowDecimals = axis.AllowDecimals,
            // recharts ignores the prop here on purpose: axis calculation behaves as if it were false.
            AllowDuplicatedCategory = false,
            Reversed = axis.Reversed,
            Hide = axis.Hide,
            TickCount = axis.TickCount,
            Ticks = axis.Ticks,
            NiceTicks = axis.NiceTicks,
            TickFormatter = axis.TickFormatter,
            ShowTick = axis.Tick.Show,
        };
    }

    private AxisSettings RadiusAxisSettings(string id)
    {
        var axis = _ctx.All<PolarRadiusAxis>().FirstOrDefault(a => a.RadiusAxisId == id);
        var categorical = IsCategoricalAxis(_layout, AxisKind.RadiusAxis);
        if (axis is null)
        {
            return new AxisSettings
            {
                Kind = AxisKind.RadiusAxis, Id = id, Type = categorical ? AxisType.Category : AxisType.Number,
                AllowDecimals = false, AllowDuplicatedCategory = true, TickCount = 5,
            };
        }
        return new AxisSettings
        {
            Kind = AxisKind.RadiusAxis,
            Id = id,
            DataKey = DataKey.Of(axis.DataKey, axis.DataKeySelector),
            Type = axis.Type == AxisType.Auto ? categorical ? AxisType.Category : AxisType.Number : axis.Type,
            Scale = axis.Scale,
            Domain = axis.Domain,
            AllowDecimals = axis.AllowDecimals,
            AllowDuplicatedCategory = axis.AllowDuplicatedCategory,
            AllowDataOverflow = axis.AllowDataOverflow,
            IncludeHidden = axis.IncludeHidden,
            Reversed = axis.Reversed,
            Hide = axis.Hide,
            TickCount = axis.TickCount,
            Ticks = axis.Ticks,
            NiceTicks = axis.NiceTicks,
            TickFormatter = axis.TickFormatter,
            ShowTick = axis.Tick.Show,
        };
    }

    private void BuildPolar(ChartModel model)
    {
        var maxRadius = Math.Min(
            Math.Abs(_ctx.Width - _offset.Left - _offset.Right),
            Math.Abs(_ctx.Height - _offset.Top - _offset.Bottom)) / 2;
        var innerRadius = _ctx.InnerRadius.Resolve(maxRadius);
        var outerRadius = _ctx.OuterRadius.Resolve(maxRadius, maxRadius * 0.8);
        var viewBox = new PolarViewBox(
            _ctx.Cx.Resolve(_ctx.Width, _ctx.Width / 2),
            _ctx.Cy.Resolve(_ctx.Height, _ctx.Height / 2),
            innerRadius, outerRadius, _ctx.StartAngle, _ctx.EndAngle);
        model.PolarViewBox = viewBox;

        var items = PolarItems().ToList();
        var angleIds = _ctx.All<PolarAngleAxis>().Select(a => a.AngleAxisId).Concat(items.Select(i => i.AngleAxisId)).Append("0").Distinct();
        var radiusIds = _ctx.All<PolarRadiusAxis>().Select(a => a.RadiusAxisId).Concat(items.Select(i => i.RadiusAxisId)).Append("0").Distinct();
        var tooltipAxisSettings = _layout == ChartLayout.Centric ? AngleAxisSettings(TooltipAxisId) : RadiusAxisSettings(TooltipAxisId);
        foreach (var id in angleIds)
        {
            model.Axes[(AxisKind.AngleAxis, id)] = ComputeAxis(AngleAxisSettings(id), (_ctx.StartAngle, _ctx.EndAngle), tooltipAxisSettings);
        }
        foreach (var id in radiusIds)
        {
            model.Axes[(AxisKind.RadiusAxis, id)] = ComputeAxis(RadiusAxisSettings(id), (innerRadius, outerRadius), tooltipAxisSettings);
        }

        foreach (var item in items)
        {
            switch (item.Element)
            {
                case PieBase pie:
                    model.Pies.Add(ComputePie(pie));
                    break;
                case Radar radar:
                    if (ComputeRadar(radar, item, model, viewBox) is { } radarGeometry)
                    {
                        model.Radars.Add(radarGeometry);
                    }
                    break;
                case RadialBar radialBar:
                    if (ComputeRadialBar(radialBar, item, model, viewBox, items, tooltipAxisSettings) is { } radialGeometry)
                    {
                        model.RadialBars.Add(radialGeometry);
                    }
                    break;
            }
        }

        var tooltipAxis = model.Axis(TooltipAxisKind, TooltipAxisId);
        model.TooltipAxis = tooltipAxis;
        if (tooltipAxis is { Scale: { } scale, Range: { } range })
        {
            var reversed = tooltipAxis.Settings.Reversed ? (range.R1, range.R0) : range;
            model.TooltipTicks = AxisTicks(tooltipAxis, scale, reversed, forTooltip: true);
            model.TooltipAxisBandSize = BandSizeOfAxis(tooltipAxis, model.TooltipTicks);
        }
        AddPolarTooltipSources(model, items);
    }

    private PieGeometry ComputePie(PieBase pie)
    {
        var data = pie.PieData;
        var dataKey = DataKey.Of(pie.DataKey, pie.DataKeySelector);
        var nameKey = new DataKey(pie.NameKey, null);
        var startAngle = pie.StartAngle;
        var endAngle = pie.EndAngle;
        var minAngle = Math.Abs(pie.MinAngle);
        var deltaSign = JsNumber.Sign(endAngle - startAngle);
        var deltaAngle = deltaSign * Math.Min(Math.Abs(endAngle - startAngle), 360);
        var absDeltaAngle = Math.Abs(deltaAngle);
        var paddingAngle = data.Count <= 1 ? 0 : pie.PaddingAngle;
        double Value(object? entry)
        {
            var raw = data.Get(entry, dataKey);
            return raw is null ? 0 : JsNumber.ToNumber(raw);
        }
        var notZeroItemCount = data.Items.Count(e => Value(e) != 0);
        var totalPaddingAngle = (absDeltaAngle >= 360 ? notZeroItemCount : notZeroItemCount - 1) * paddingAngle;
        var realTotalAngle = absDeltaAngle - notZeroItemCount * minAngle - totalPaddingAngle;
        var sum = data.Items.Sum(e => data.Get(e, dataKey) is { } v && JsNumber.IsNumber(v) ? JsNumber.ToNumber(v) : 0);
        var sectors = new List<SectorItem>();
        if (sum > 0)
        {
            var width = _offset.Width;
            var height = _offset.Height;
            var maxPieRadius = Math.Min(width, height) / 2;
            var cx = _offset.Left + pie.Cx.Resolve(width, width / 2);
            var cy = _offset.Top + pie.Cy.Resolve(height, height / 2);
            var inner = pie.InnerRadius.Resolve(maxPieRadius);
            var outer = pie.OuterRadius.Resolve(maxPieRadius, maxPieRadius * 0.8);
            SectorItem? prev = null;
            for (var i = 0; i < data.Count; i++)
            {
                var entry = data.Items[i];
                var raw = data.Get(entry, dataKey);
                var val = raw is not null && JsNumber.IsNumber(raw) ? JsNumber.ToNumber(raw) : 0;
                var name = data.Get(entry, nameKey) ?? i;
                var percent = val / sum;
                var cell = i < pie.Cells.Count ? pie.Cells[i] : null;
                var fill = cell?.Fill ?? data.Get(entry, FillKey) as string ?? pie.Fill ?? "#808080";
                var tempStart = prev is not null ? prev.EndAngle + deltaSign * paddingAngle * (val != 0 ? 1 : 0) : startAngle;
                var tempEnd = tempStart + deltaSign * ((val != 0 ? minAngle : 0) + percent * realTotalAngle);
                var midAngle = (tempStart + tempEnd) / 2;
                var middleRadius = (inner + outer) / 2;
                prev = new SectorItem
                {
                    Cx = cx, Cy = cy, InnerRadius = inner, OuterRadius = outer, StartAngle = tempStart, EndAngle = tempEnd,
                    MidAngle = midAngle, MiddleRadius = middleRadius, Percent = percent, PaddingAngle = deltaSign * paddingAngle,
                    Name = JsNumber.ToDisplayString(name), Value = val, Payload = entry, Fill = fill,
                    Stroke = cell?.Stroke ?? data.Get(entry, StrokeKey) as string ?? pie.Stroke ?? "#fff", Cell = cell,
                    TooltipPosition = Shapes.PolarToCartesian(cx, cy, middleRadius, midAngle),
                };
                sectors.Add(prev);
            }
        }
        var maxRadius = pie.MaxRadius is { } max and not 0 ? max : Math.Sqrt(_offset.Width * _offset.Width + _offset.Height * _offset.Height) / 2;
        return new PieGeometry { Element = pie, Data = data, Sectors = sectors, MaxRadius = maxRadius };
    }

    private static readonly DataKey StrokeKey = new("stroke", null);

    private RadarGeometry? ComputeRadar(Radar radar, ItemRef item, ChartModel model, PolarViewBox viewBox)
    {
        var angleAxis = model.Axis(AxisKind.AngleAxis, item.AngleAxisId);
        var radiusAxis = model.Axis(AxisKind.RadiusAxis, item.RadiusAxisId);
        if (angleAxis?.Scale is null || radiusAxis?.Scale is null || item.DataKey is null)
        {
            return null;
        }
        var bandSize = IsCategoricalAxis(_layout, AxisKind.RadiusAxis)
            ? BandSizeOfAxis(radiusAxis, radiusAxis.Ticks)
            : BandSizeOfAxis(angleAxis, angleAxis.Ticks);
        if (bandSize is null)
        {
            return null;
        }
        var angleBandSize = angleAxis.Settings.Type != AxisType.Number ? bandSize.Value : 0;
        var isRange = false;
        var points = new List<RadarPoint>();
        for (var i = 0; i < _data.Count; i++)
        {
            var entry = _data[i];
            var name = angleAxis.Settings.DataKey is null ? i : Get(entry, angleAxis.Settings.DataKey) ?? i;
            var value = Get(entry, item.DataKey);
            var angle = (angleAxis.Scale.Map(name) ?? 0) + angleBandSize;
            var pointValue = DataAccess.IsArray(value) ? DataAccess.Items(value) is { Count: > 0 } items ? items[^1] : null : value;
            var radius = pointValue is null ? 0 : radiusAxis.Scale.Map(pointValue) ?? 0;
            if (DataAccess.IsArray(value) && DataAccess.Items(value).Count >= 2)
            {
                isRange = true;
            }
            var p = Shapes.PolarToCartesian(viewBox.Cx, viewBox.Cy, radius, angle);
            points.Add(new RadarPoint
            {
                X = p.X, Y = p.Y, Name = name, Value = value, Cx = viewBox.Cx, Cy = viewBox.Cy, Radius = radius, Angle = angle,
                Payload = entry,
            });
        }
        var baseLine = new List<RadarPoint>();
        if (isRange)
        {
            foreach (var point in points)
            {
                if (DataAccess.IsArray(point.Value))
                {
                    var baseValue = DataAccess.Items(point.Value) is { Count: > 0 } items ? items[0] : null;
                    var radius = baseValue is null ? 0 : radiusAxis.Scale.Map(baseValue) ?? 0;
                    var p = Shapes.PolarToCartesian(viewBox.Cx, viewBox.Cy, radius, point.Angle);
                    baseLine.Add(new RadarPoint
                    {
                        X = p.X, Y = p.Y, Name = point.Name, Value = point.Value, Cx = point.Cx, Cy = point.Cy, Radius = radius,
                        Angle = point.Angle, Payload = point.Payload,
                    });
                }
                else
                {
                    baseLine.Add(point);
                }
            }
        }
        return new RadarGeometry { Element = radar, Points = points, BaseLinePoints = baseLine, IsRange = isRange };
    }

    private RadialBarGeometry? ComputeRadialBar(RadialBar radialBar, ItemRef item, ChartModel model, PolarViewBox viewBox,
        IReadOnlyList<ItemRef> items, AxisSettings tooltipAxis)
    {
        var angleAxis = model.Axis(AxisKind.AngleAxis, item.AngleAxisId);
        var radiusAxis = model.Axis(AxisKind.RadiusAxis, item.RadiusAxisId);
        if (angleAxis?.Scale is null || radiusAxis?.Scale is null || radiusAxis.ItemTicks is not { } radiusTicks
            || angleAxis.Ticks is not { } angleTicks)
        {
            return null;
        }
        var centric = _layout == ChartLayout.Centric;
        var visible = items.Where(i => i is { Kind: SeriesKind.RadialBar, Hide: false }
            && (centric ? i.AngleAxisId == item.AngleAxisId : i.RadiusAxisId == item.RadiusAxisId)).ToList();
        var sizeList = BarSizeList(visible, null);
        var bandSize = IsCategoricalAxis(_layout, AxisKind.RadiusAxis)
            ? BandSizeOfAxis(radiusAxis, radiusTicks)
            : BandSizeOfAxis(angleAxis, angleTicks);
        var barBandSize = (centric ? BandSizeOfAxis(angleAxis, angleTicks, true) : BandSizeOfAxis(radiusAxis, radiusTicks, true))
            ?? radialBar.MaxBarSize ?? _ctx.MaxBarSize ?? 0;
        var positions = AllBarPositions(sizeList, _ctx.MaxBarSize, barBandSize, bandSize, radialBar.MaxBarSize);
        var pos = positions?.FirstOrDefault(p => p.StackId == item.StackId && item.DataKey is not null && p.DataKeys.Contains(item.DataKey));
        if (pos is null || bandSize is null)
        {
            return null;
        }
        var numericAxis = centric ? radiusAxis : angleAxis;
        var baseValue = BaseValueOfBar(numericAxis);
        var stacked = item.StackId is not null
            ? StackGroups(centric ? RadiusAxisSettings(item.RadiusAxisId) : AngleAxisSettings(item.AngleAxisId), tooltipAxis) is { } groups
            && groups.TryGetValue(radialBar.SeriesId, out var series) ? series : null
            : null;
        var sectors = new List<SectorItem>();
        for (var index = 0; index < _data.Count; index++)
        {
            var entry = _data[index];
            double? v0, v1;
            object? value;
            if (stacked is not null)
            {
                if (index >= stacked.Length)
                {
                    continue;
                }
                var (t0, t1) = TruncateByDomain(stacked[index], numericAxis.Scale!.Domain);
                v0 = t0;
                v1 = t1;
                value = new object?[] { t0, t1 };
            }
            else
            {
                var raw = Get(entry, item.DataKey);
                if (DataAccess.IsArray(raw))
                {
                    var arr = DataAccess.Items(raw);
                    v0 = arr.Count > 0 && arr[0] is not null ? JsNumber.ToNumber(arr[0]) : null;
                    v1 = arr.Count > 1 && arr[1] is not null ? JsNumber.ToNumber(arr[1]) : null;
                    value = raw;
                }
                else
                {
                    v0 = baseValue is null ? null : JsNumber.ToNumber(baseValue);
                    v1 = raw is null ? null : JsNumber.ToNumber(raw);
                    value = raw;
                }
            }
            double? innerRadius, outerRadius, startAngle, endAngle;
            (double, double, double, double)? background = null;
            if (!centric)
            {
                startAngle = angleAxis.Scale.Map(v0) ?? viewBox.StartAngle;
                endAngle = angleAxis.Scale.Map(v1) ?? viewBox.EndAngle;
                innerRadius = CateCoordinateOfBar(radiusAxis, radiusTicks, pos.Offset, bandSize.Value, entry, index);
                outerRadius = null;
                if (innerRadius is not null)
                {
                    outerRadius = innerRadius + pos.Size;
                    var delta = endAngle.Value - startAngle.Value;
                    if (Math.Abs(radialBar.MinPointSize) > 0 && Math.Abs(delta) < Math.Abs(radialBar.MinPointSize))
                    {
                        endAngle += JsNumber.Sign(delta != 0 ? delta : radialBar.MinPointSize) * (Math.Abs(radialBar.MinPointSize) - Math.Abs(delta));
                    }
                    background = (innerRadius.Value, outerRadius.Value, viewBox.StartAngle, viewBox.EndAngle);
                }
            }
            else
            {
                innerRadius = radiusAxis.Scale.Map(v0);
                outerRadius = radiusAxis.Scale.Map(v1);
                startAngle = CateCoordinateOfBar(angleAxis, angleTicks, pos.Offset, bandSize.Value, entry, index);
                endAngle = null;
                if (innerRadius is not null && outerRadius is not null && startAngle is not null)
                {
                    endAngle = startAngle + pos.Size;
                    var deltaRadius = outerRadius.Value - innerRadius.Value;
                    if (Math.Abs(radialBar.MinPointSize) > 0 && Math.Abs(deltaRadius) < Math.Abs(radialBar.MinPointSize))
                    {
                        outerRadius += JsNumber.Sign(deltaRadius != 0 ? deltaRadius : radialBar.MinPointSize) * (Math.Abs(radialBar.MinPointSize) - Math.Abs(deltaRadius));
                    }
                }
            }
            var cell = index < radialBar.Cells.Count ? radialBar.Cells[index] : null;
            var fill = cell?.Fill ?? Get(entry, FillKey) as string ?? radialBar.Fill;
            sectors.Add(new SectorItem
            {
                Cx = viewBox.Cx, Cy = viewBox.Cy,
                InnerRadius = innerRadius ?? double.NaN, OuterRadius = outerRadius ?? double.NaN,
                StartAngle = startAngle ?? double.NaN, EndAngle = endAngle ?? double.NaN,
                Value = stacked is not null ? value : v1, Payload = entry, Fill = fill, Stroke = cell?.Stroke ?? radialBar.Stroke,
                Cell = cell, Background = background,
                Name = radialBar.Name ?? radialBar.DataKey,
            });
        }
        return new RadialBarGeometry { Element = radialBar, Sectors = sectors };
    }

    private static void AddPolarTooltipSources(ChartModel model, IReadOnlyList<ItemRef> items)
    {
        foreach (var item in items)
        {
            switch (item.Element)
            {
                case PieBase pie:
                {
                    var geometry = model.Pies.FirstOrDefault(p => p.Element == pie);
                    var activeFill = pie.ActiveShape.Show ? pie.ActiveShape.Fill : null;
                    model.TooltipSources.Add(new TooltipSource
                    {
                        Element = pie,
                        Kind = SeriesKind.Pie,
                        DataKey = item.DataKey,
                        Name = TooltipName(pie.Name, item.DataKey),
                        Color = pie.Fill,
                        Type = pie.TooltipType,
                        Position = index => geometry is not null && index >= 0 && index < geometry.Sectors.Count ? geometry.Sectors[index].TooltipPosition : null,
                        ItemPayload = index =>
                        {
                            if (geometry is null || index < 0 || index >= geometry.Sectors.Count)
                            {
                                return null;
                            }
                            var sector = geometry.Sectors[index];
                            var color = activeFill ?? sector.Fill;
                            return
                            [
                                new TooltipPayloadEntry
                                {
                                    Name = sector.Name,
                                    Value = geometry.Data.Get(sector.Payload, item.DataKey),
                                    Payload = sector.Payload,
                                    DataKey = item.DataKey?.Name,
                                    Type = pie.TooltipType,
                                    Color = color,
                                    Fill = color,
                                    Stroke = pie.Stroke ?? "#fff",
                                    StrokeWidth = pie.StrokeWidth,
                                    GraphicalItemId = pie.SeriesId,
                                    PayloadAccessor = geometry.Data.Accessor,
                                },
                            ];
                        },
                    });
                    break;
                }
                case Radar radar:
                    model.TooltipSources.Add(new TooltipSource
                    {
                        Element = radar, Kind = SeriesKind.Radar, DataKey = item.DataKey, Name = TooltipName(radar.Name, item.DataKey),
                        Color = LegendColor(radar.Stroke, radar.Fill), Fill = radar.Fill, Stroke = radar.Stroke, Unit = radar.Unit,
                        Type = radar.TooltipType,
                    });
                    break;
                case RadialBar radialBar:
                    model.TooltipSources.Add(new TooltipSource
                    {
                        Element = radialBar, Kind = SeriesKind.RadialBar, DataKey = item.DataKey, Name = TooltipName(radialBar.Name, item.DataKey),
                        Color = radialBar.Fill, Fill = radialBar.Fill, Stroke = radialBar.Stroke, Type = radialBar.TooltipType,
                    });
                    break;
            }
        }
    }
}
