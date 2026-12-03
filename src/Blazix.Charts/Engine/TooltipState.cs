using Blazix.Charts.Core;

namespace Blazix.Charts.Engine;

/// <summary>What the tooltip, cursor and active shapes show right now (recharts' tooltip selectors).</summary>
internal sealed class TooltipView
{
    public TooltipEventType EventType { get; init; }
    public bool IsActive { get; init; }
    public string? ActiveIndex { get; init; }
    public ChartPoint? Coordinate { get; init; }
    public object? Label { get; init; }
    public string? ActiveDataKey { get; init; }
    public string? ActiveGraphicalItemId { get; init; }

    /// <summary>The entries, before the tooltip's own filtering (what active points match against).</summary>
    public IReadOnlyList<TooltipPayloadEntry> RawPayload { get; init; } = [];

    /// <summary>The entries the tooltip shows.</summary>
    public IReadOnlyList<TooltipPayloadEntry> Payload { get; init; } = [];

    public int? ActiveNumericIndex => ActiveIndex is not null && int.TryParse(ActiveIndex, out var i) ? i : null;

    public bool IsActivePayload(object? payload) => payload is not null && RawPayload.Any(p => ReferenceEquals(p.Payload, payload));
}

internal static class TooltipLogic
{
    public static TooltipEventType EventType(ChartContext ctx)
    {
        var shared = ctx.All<Tooltip>().FirstOrDefault()?.Shared;
        if (shared is null)
        {
            return ctx.DefaultTooltipEventType;
        }
        var type = shared.Value ? TooltipEventType.Axis : TooltipEventType.Item;
        return ctx.ValidateTooltipEventTypes.Contains(type) ? type : ctx.DefaultTooltipEventType;
    }

    private static Interaction? MouseInteraction(ChartContext ctx, TooltipEventType type, TooltipTrigger trigger) =>
        (type, trigger) switch
        {
            (TooltipEventType.Axis, TooltipTrigger.Click) => ctx.Tooltip.AxisClick,
            (TooltipEventType.Axis, _) => ctx.Tooltip.AxisHover,
            (_, TooltipTrigger.Click) => ctx.Tooltip.ItemClick,
            _ => ctx.Tooltip.ItemHover,
        };

    /// <summary>recharts' <c>combineTooltipInteractionState</c>.</summary>
    private static (bool Active, string? Index, ChartPoint? Coordinate, string? DataKey, string? ItemId) InteractionState(
        ChartContext ctx, TooltipEventType type, Tooltip? tooltip)
    {
        var trigger = tooltip?.Trigger ?? TooltipTrigger.Hover;
        var mouse = MouseInteraction(ctx, type, trigger)!;
        if (mouse.Active)
        {
            return (true, mouse.Index, mouse.Coordinate, mouse.DataKey, mouse.GraphicalItemId);
        }
        var keyboard = ctx.Tooltip.Keyboard;
        if (keyboard.Active)
        {
            return (true, keyboard.Index, keyboard.Coordinate, keyboard.DataKey, keyboard.GraphicalItemId);
        }
        var activeFromProps = tooltip?.Active == true;
        if (mouse.Index is not null)
        {
            if (activeFromProps)
            {
                return (true, mouse.Index, mouse.Coordinate, mouse.DataKey, mouse.GraphicalItemId);
            }
        }
        else if (tooltip?.DefaultIndex is { } defaultIndex)
        {
            return (true, defaultIndex.ToString(System.Globalization.CultureInfo.InvariantCulture), null, null, null);
        }
        return (false, null, mouse.Coordinate, null, null);
    }

    /// <summary>recharts' <c>combineActiveTooltipIndex</c>: clamps to the data, and drops indexes outside a numeric domain.</summary>
    public static string? ActiveIndex(ChartContext ctx, ChartModel model, string? desired)
    {
        if (desired is null)
        {
            return null;
        }
        if (!double.TryParse(desired, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var asNumber)
            || !double.IsFinite(asNumber))
        {
            return desired;
        }
        var data = ctx.Data.Items;
        var upper = data.Count > 0 ? data.Count - 1 : double.PositiveInfinity;
        var clamped = Math.Max(0, Math.Min(asNumber, upper));
        var text = JsNumber.Format(clamped);
        if (data.Count == 0)
        {
            return text;
        }
        var entry = data[(int)clamped];
        if (entry is null)
        {
            return text;
        }
        var axis = model.TooltipAxis;
        if (axis?.Settings.DataKey is { } key && axis.Domain is { Count: 2 } domain
            && JsNumber.IsNumeric(domain[0]) && JsNumber.IsNumeric(domain[1]) && ctx.Data.Get(entry, key) is { } value)
        {
            var n = JsNumber.ToNumber(value);
            var d0 = JsNumber.ToNumber(domain[0]);
            var d1 = JsNumber.ToNumber(domain[1]);
            if (!double.IsFinite(n) || n < Math.Min(d0, d1) || n > Math.Max(d0, d1))
            {
                return null;
            }
        }
        return text;
    }

    /// <summary>recharts' <c>combineCoordinateForDefaultIndex</c>.</summary>
    public static ChartPoint? CoordinateForIndex(ChartContext ctx, ChartModel model, string? index, IReadOnlyList<TooltipSource> sources)
    {
        if (index is null || !int.TryParse(index, out var i))
        {
            return null;
        }
        if (sources.FirstOrDefault()?.Position?.Invoke(i) is { } position)
        {
            return position;
        }
        var ticks = model.TooltipTicks;
        if (ticks is null || i < 0 || i >= ticks.Count)
        {
            return null;
        }
        var tick = ticks[i];
        return model.Layout == ChartLayout.Horizontal
            ? new ChartPoint(tick.Coordinate, (model.Offset.Top + ctx.Height) / 2)
            : new ChartPoint((model.Offset.Left + ctx.Width) / 2, tick.Coordinate);
    }

    private static IReadOnlyList<TooltipSource> Configurations(ChartContext ctx, ChartModel model, TooltipEventType type, Tooltip? tooltip)
    {
        var all = model.TooltipSources;
        if (type == TooltipEventType.Axis)
        {
            return all;
        }
        if (all.Count == 0)
        {
            return [];
        }
        var trigger = tooltip?.Trigger ?? TooltipTrigger.Hover;
        var filterId = trigger == TooltipTrigger.Hover ? ctx.Tooltip.ItemHover.GraphicalItemId : ctx.Tooltip.ItemClick.GraphicalItemId;
        if (filterId is null && tooltip?.DefaultIndex is not null)
        {
            return [all[0]];
        }
        return all.Where(s => s.Element.SeriesId == filterId).ToList();
    }

    public static TooltipView Compute(ChartContext ctx, ChartModel model)
    {
        var tooltip = ctx.All<Tooltip>().FirstOrDefault();
        var type = EventType(ctx);
        var state = InteractionState(ctx, type, tooltip);
        var activeIndex = ActiveIndex(ctx, model, state.Index);
        var configurations = Configurations(ctx, model, type, tooltip);
        var coordinate = state.Coordinate ?? CoordinateForIndex(ctx, model, state.Index, configurations);
        object? label = null;
        if (activeIndex is not null && int.TryParse(activeIndex, out var n) && n >= 0 && model.TooltipTicks is { } ticks && n < ticks.Count)
        {
            label = ticks[n].Value;
        }
        var payload = activeIndex is null ? [] : Payload(ctx, model, configurations, activeIndex, type == TooltipEventType.Axis ? label : null, type);
        var isActive = (tooltip?.Active ?? (state.Active && activeIndex is not null));
        IReadOnlyList<TooltipPayloadEntry> shown = isActive ? payload : [];
        if (tooltip?.FilterNull != false && shown.Count > 0)
        {
            shown = shown.Where(e => e.Value is not null && (!e.Hide || tooltip?.IncludeHidden == true)).ToList();
        }
        return new TooltipView
        {
            EventType = type,
            IsActive = isActive,
            ActiveIndex = activeIndex,
            Coordinate = coordinate,
            Label = type == TooltipEventType.Axis ? label : null,
            ActiveDataKey = state.DataKey,
            ActiveGraphicalItemId = state.ItemId,
            RawPayload = payload,
            Payload = shown,
        };
    }

    /// <summary>recharts' <c>combineTooltipPayload</c>.</summary>
    private static List<TooltipPayloadEntry> Payload(ChartContext ctx, ChartModel model, IReadOnlyList<TooltipSource> sources,
        string activeIndex, object? activeLabel, TooltipEventType type)
    {
        var result = new List<TooltipPayloadEntry>();
        var tooltipAxisKey = model.TooltipAxis?.Settings.DataKey;
        int.TryParse(activeIndex, out var index);
        foreach (var source in sources)
        {
            if (source.ItemPayload is not null)
            {
                if (source.ItemPayload(index) is { } items)
                {
                    result.AddRange(items.Select(e => new TooltipPayloadEntry
                    {
                        Name = e.Name, Value = e.Value, Payload = e.Payload, DataKey = e.DataKey, Type = e.Type ?? source.Type,
                        Color = e.Color ?? source.Color, Fill = e.Fill ?? source.Fill, Stroke = e.Stroke, StrokeWidth = e.StrokeWidth,
                        Unit = source.Unit, Hide = source.Element.Hide, GraphicalItemId = source.Element.SeriesId,
                        PayloadAccessor = e.PayloadAccessor,
                    }));
                }
                continue;
            }
            var data = ctx.Data.Items;
            object? entry;
            if (tooltipAxisKey is not null && type == TooltipEventType.Axis)
            {
                var key = DomainKeyComparer.Key(activeLabel);
                entry = data.FirstOrDefault(d => d is not null
                    && DomainKeyComparer.Instance.Equals(DomainKeyComparer.Key(ctx.Data.Get(d, tooltipAxisKey)), key));
            }
            else
            {
                entry = index >= 0 && index < data.Count ? data[index] : null;
            }
            var dataKey = source.DataKey ?? tooltipAxisKey;
            var fill = source.Fill;
            if (source.Kind == SeriesKind.RadialBar)
            {
                var geometry = model.RadialBars.FirstOrDefault(g => g.Element == source.Element);
                fill = geometry?.Sectors.FirstOrDefault(s => ReferenceEquals(s.Payload, entry))?.Fill ?? fill;
            }
            result.Add(new TooltipPayloadEntry
            {
                Name = source.Name,
                Value = ctx.Data.Get(entry, dataKey),
                Payload = entry,
                DataKey = dataKey?.Name,
                Color = source.Color,
                Fill = fill,
                Stroke = source.Stroke,
                StrokeWidth = source.Element.StrokeWidth,
                Unit = source.Unit,
                Type = source.Type,
                Hide = source.Element.Hide,
                GraphicalItemId = source.Element.SeriesId,
                PayloadAccessor = ctx.Data.Accessor,
            });
        }
        return result;
    }

    /// <summary>The chart's direction, for arrow keys (recharts' <c>selectChartDirection</c>).</summary>
    private static bool IsLeftToRight(ChartContext ctx) => ctx.Layout switch
    {
        ChartLayout.Horizontal => !ctx.All<XAxis>().Any(a => a.Reversed),
        ChartLayout.Vertical => false,
        _ => true,
    };

    /// <summary>recharts' keyboard middleware: focus shows index 0, arrows move, Enter toggles, blur hides.</summary>
    public static bool HandleKeyboard(ChartContext ctx, ChartModel model, string action)
    {
        if (!ctx.AccessibilityLayer)
        {
            return false;
        }
        var keyboard = ctx.Tooltip.Keyboard;
        var sources = model.TooltipSources;
        switch (action)
        {
            case "focus":
                if (keyboard.Active || keyboard.Index is not null)
                {
                    return false;
                }
                keyboard.Set(true, "0", CoordinateForIndex(ctx, model, "0", sources));
                return true;
            case "blur":
                if (!keyboard.Active)
                {
                    return false;
                }
                keyboard.Active = false;
                return true;
            case "ArrowRight" or "ArrowLeft" or "Enter":
                break;
            default:
                return false;
        }
        var resolved = ActiveIndex(ctx, model, keyboard.Index);
        var current = resolved is not null && int.TryParse(resolved, out var c) ? c : -1;
        if (current < 0)
        {
            return false;
        }
        if (action == "Enter")
        {
            keyboard.Set(!keyboard.Active, keyboard.Index, CoordinateForIndex(ctx, model, keyboard.Index, sources));
            return true;
        }
        var direction = IsLeftToRight(ctx) ? 1 : -1;
        var movement = action == "ArrowRight" ? 1 : -1;
        var next = current + movement * direction;
        if (model.TooltipTicks is null || next >= model.TooltipTicks.Count || next < 0)
        {
            return false;
        }
        var nextText = next.ToString(System.Globalization.CultureInfo.InvariantCulture);
        keyboard.Set(true, nextText, CoordinateForIndex(ctx, model, nextText, sources));
        return true;
    }
}
