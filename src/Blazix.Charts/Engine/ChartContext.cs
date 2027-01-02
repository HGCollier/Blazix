using System.Diagnostics;
using Blazix.Charts.Core;
using Microsoft.JSInterop;

namespace Blazix.Charts.Engine;

/// <summary>Which tooltip a chart shows: one per category (axis) or one per shape (item).</summary>
internal enum TooltipEventType
{
    Axis,
    Item,
}

/// <summary>How a chart animates right now.</summary>
internal enum AnimationPhase
{
    /// <summary>Interactive, but the browser module didn't load: series are drawn where they end.</summary>
    Static,

    /// <summary>
    /// Not drawn yet: rendered on the server, or interactive before the browser has measured the chart.
    /// </summary>
    Pending,

    /// <summary>Interactive with the browser module: series animate.</summary>
    Live,
}

/// <summary>One kind of tooltip interaction: hover or click, on the axis or an item, or the keyboard.</summary>
internal sealed class Interaction
{
    public bool Active { get; set; }
    public string? Index { get; private set; }
    public ChartPoint? Coordinate { get; private set; }
    public string? DataKey { get; private set; }
    public string? GraphicalItemId { get; private set; }

    public void Set(bool active, string? index, ChartPoint? coordinate, string? dataKey = null, string? itemId = null)
    {
        Active = active;
        Index = index;
        Coordinate = coordinate;
        DataKey = dataKey;
        GraphicalItemId = itemId;
    }
}

/// <summary>The tooltip slice of the recharts store: what the pointer, a click and the keyboard last did.</summary>
internal sealed class TooltipInteractions
{
    public Interaction AxisHover { get; } = new();
    public Interaction AxisClick { get; } = new();
    public Interaction ItemHover { get; } = new();
    public Interaction ItemClick { get; } = new();
    public Interaction Keyboard { get; } = new();
}

/// <summary>An item's animation: what it last drew, what it's heading to, and when it started.</summary>
internal sealed class AnimationClock
{
    public object? Target { get; set; }
    public object? Previous { get; set; }
    public object? LastRendered { get; set; }
    public double StartMs { get; set; }
    public double Duration { get; set; }
    public Func<double, double> Ease { get; set; } = static t => t;
    public bool Active { get; set; }
    public bool Running { get; set; }

    /// <summary>Whether the current render drew the item.</summary>
    public bool Drawn { get; set; }

    public double LongestAnimatedLength { get; set; }
    public double StartingPoint { get; set; }
}

/// <summary>
/// A chart's shared state, what redux holds in recharts: the chart's options, the elements that registered, the
/// browser measurements, the tooltip interaction and the animations. The chart cascades it to its elements.
/// </summary>
internal sealed class ChartContext
{
    private readonly List<ChartElement> _elements = [];
    private readonly Dictionary<(string Text, string FontKey), (double Width, double Height)> _textSizes = [];
    private readonly HashSet<(string Text, string FontKey)> _pendingText = [];
    private readonly Dictionary<string, string> _fonts = [];
    private readonly Dictionary<string, AnimationClock> _animations = [];
    private long _order;
    private static long _chartIds;

    public ChartContext()
    {
        ChartId = "recharts" + Interlocked.Increment(ref _chartIds);
    }

    /// <summary>A unique id for clip paths and gradients.</summary>
    public string ChartId { get; set; }

    public ChartKind ChartKind { get; set; }
    public TooltipEventType DefaultTooltipEventType { get; set; } = TooltipEventType.Axis;
    public TooltipEventType[] ValidateTooltipEventTypes { get; set; } = [TooltipEventType.Axis];
    public ChartLayout Layout { get; set; } = ChartLayout.Horizontal;
    public Margin Margin { get; set; } = Margin.Default;
    public double Width { get; set; }
    public double Height { get; set; }
    public ChartData Data { get; set; } = ChartData.Empty;
    public Length BarCategoryGap { get; set; } = "10%";
    public Length BarGap { get; set; } = 4;
    public Length? BarSize { get; set; }
    public double? MaxBarSize { get; set; }
    public StackOffset StackOffset { get; set; }
    public bool ReverseStackOrder { get; set; }
    public AreaBaseValue? BaseValue { get; set; }
    public bool AccessibilityLayer { get; set; } = true;

    public bool IsPolar { get; set; }
    public Length Cx { get; set; } = "50%";
    public Length Cy { get; set; } = "50%";
    public Length InnerRadius { get; set; } = 0;
    public Length OuterRadius { get; set; } = "80%";
    public double StartAngle { get; set; }
    public double EndAngle { get; set; } = 360;

    public bool IsInteractive { get; set; }
    public bool PrefersReducedMotion { get; set; }
    public (double Width, double Height) LegendSize { get; set; }

    public TooltipInteractions Tooltip { get; } = new();

    /// <summary>Bumped whenever an element or option changes, so the layout is recomputed.</summary>
    public int Version { get; private set; }

    /// <summary>Called when something changed that needs the chart redrawn.</summary>
    public Action? OnInvalidate { get; set; }

    public long NextOrder() => ++_order;

    public IReadOnlyList<ChartElement> Elements => _elements;

    public IEnumerable<T> All<T>() where T : ChartElement => _elements.OfType<T>();

    public void Register(ChartElement element)
    {
        _elements.Add(element);
        _elements.Sort(static (a, b) => a.Order.CompareTo(b.Order));
    }

    public void Unregister(ChartElement element) => _elements.Remove(element);

    /// <summary>Marks the layout out of date without redrawing it now.</summary>
    public void Touch() => Version++;

    public void Invalidate()
    {
        Version++;
        OnInvalidate?.Invoke();
    }

    /// <summary>Whether the chart is rendering its own children, which hands them freshly created objects.</summary>
    public bool RenderingChildren { get; set; }

    /// <summary>An element got new objects while the chart rendered it, which may or may not be new values.</summary>
    public bool SoftChangePending { get; set; }

    /// <summary>
    /// An element got new objects as parameters. Outside the chart's own render, they're a change; during it, they're
    /// noted, and the chart redraws once after a render its own parent caused (see <c>ChartBase.OnAfterRenderAsync</c>).
    /// </summary>
    public void SoftInvalidate()
    {
        if (RenderingChildren)
        {
            SoftChangePending = true;
            return;
        }
        Invalidate();
    }

    /// <summary>
    /// A string's rendered size (getStringSize in recharts), as the browser measured it, or 0 × 0 until it has (which is
    /// what recharts gets while rendering on the server). <paramref name="fontKey"/> names whose font to measure with:
    /// "" is the page default.
    /// </summary>
    public (double Width, double Height) MeasureText(string? text, string fontKey = "")
    {
        if (text is null)
        {
            return (0, 0);
        }
        var key = (text, fontKey);
        if (_textSizes.TryGetValue(key, out var size))
        {
            return size;
        }
        if (IsInteractive)
        {
            _pendingText.Add(key);
        }
        return (0, 0);
    }

    public bool HasPendingMeasurements => _pendingText.Count > 0;

    public IReadOnlyList<(string Text, string FontKey)> TakePendingMeasurements()
    {
        var list = _pendingText.ToList();
        _pendingText.Clear();
        return list;
    }

    public void SetTextSize(string text, string fontKey, double width, double height) => _textSizes[(text, fontKey)] = (width, height);

    /// <summary>Records the font an axis' labels render in; a change drops that axis' measurements.</summary>
    public bool SetFont(string fontKey, string font)
    {
        if (_fonts.TryGetValue(fontKey, out var previous) && previous == font)
        {
            return false;
        }
        var changed = _fonts.ContainsKey(fontKey);
        _fonts[fontKey] = font;
        if (changed)
        {
            foreach (var key in _textSizes.Keys.Where(k => k.FontKey == fontKey).ToList())
            {
                _textSizes.Remove(key);
            }
        }
        return changed;
    }

    public IEnumerable<string> KnownFontKeys => _fonts.Keys;

    private static double NowMs => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    /// <summary>Where the chart is in its life, which decides how its series animate.</summary>
    public AnimationPhase Phase { get; set; }

    public bool AnimationsAllowed(AnimationMode mode) => mode switch
    {
        AnimationMode.On => Phase != AnimationPhase.Static,
        AnimationMode.Off => false,
        _ => Phase != AnimationPhase.Static && !PrefersReducedMotion,
    };

    /// <summary>
    /// Whether a series animates in the browser (charts.js interpolates its shapes) rather than by C# rendering frames.
    /// Custom shapes are drawn by the app's own markup, which the browser can't recompute, so they keep C# frames.
    /// </summary>
    public bool AnimatesInBrowser(AnimationMode mode, bool customShape) =>
        Phase == AnimationPhase.Live && !customShape && AnimationsAllowed(mode);

    private AnimationClock Clock(string key)
    {
        if (!_animations.TryGetValue(key, out var clock))
        {
            clock = new AnimationClock();
            _animations[key] = clock;
        }
        clock.Drawn = true;
        return clock;
    }

    /// <summary>
    /// Starts a render, dropping the animations of items the last one didn't draw (hidden or removed ones), as an
    /// unmounted item loses its animation in recharts.
    /// </summary>
    public void StartRender()
    {
        foreach (var (key, clock) in _animations)
        {
            if (!clock.Drawn)
            {
                _animations.Remove(key);
            }
            clock.Drawn = false;
        }
    }

    public bool AnyAnimationRunning => _animations.Values.Any(a => a.Running);

    /// <summary>
    /// The progress (0–1, eased) of <paramref name="key"/>'s animation toward <paramref name="target"/>; a target
    /// that differs from the last one starts a new animation (<c>useAnimationId</c> in recharts).
    /// </summary>
    public (double T, AnimationClock Clock) Animate(
        string key, object target, IEqualityComparer<object> comparer, AnimationMode mode, double begin, double duration,
        AnimationEasing easing, bool browser)
    {
        if (!AnimationsAllowed(mode))
        {
            // An animation under way stops (reduced motion, say, is only known once the browser module loads), and the next
            // one starts from here.
            var stopped = Clock(key);
            stopped.Running = false;
            stopped.Target = null;
            return (1, stopped);
        }
        if (Phase == AnimationPhase.Pending)
        {
            // Before the chart is live it shows where its entry animation starts, as recharts does in its first frame.
            return (0, new AnimationClock { Active = true, Running = true });
        }
        if (browser)
        {
            return (1, new AnimationClock());
        }
        var clock = Clock(key);
        var now = NowMs;
        const bool active = true;
        if (clock.Target is null || !comparer.Equals(clock.Target, target))
        {
            clock.Previous = clock.LastRendered;
            clock.Target = target;
            clock.Active = active;
            if (easing == AnimationEasing.Spring)
            {
                var (ease, springDuration) = Easing.Spring();
                clock.Ease = ease;
                clock.Duration = springDuration;
            }
            else
            {
                clock.Ease = Easing.Bezier(easing);
                clock.Duration = duration;
            }
            clock.StartMs = now + begin;
            clock.Running = active;
            clock.StartingPoint = clock.LongestAnimatedLength;
        }
        // Reduced motion is only known once the browser module loads; an animation already under way stops then.
        if (!clock.Active || !AnimationsAllowed(mode))
        {
            clock.Running = false;
            return (1, clock);
        }
        var elapsed = now - clock.StartMs;
        if (elapsed <= 0)
        {
            return (0, clock);
        }
        if (elapsed >= clock.Duration)
        {
            clock.Running = false;
            return (1, clock);
        }
        return (clock.Ease(elapsed / clock.Duration), clock);
    }

    public IJSObjectReference? Controller { get; set; }
}
