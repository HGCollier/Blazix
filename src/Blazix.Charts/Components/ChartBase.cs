using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Blazix.Charts.Engine;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Blazix.Charts;

/// <summary>
/// The root of every chart (<c>CategoricalChart</c> and <c>RechartsWrapper</c> in recharts): it lays out its elements
/// and renders the wrapper, the SVG surface, the legend and the tooltip.
/// </summary>
public abstract partial class ChartBase : IAsyncDisposable
{
    private const string ModulePath = "./_content/Blazix.Charts/charts.js";

    private ChartModel? _model;
    private int _modelVersion = -1;
    // The model the browser hit-tests against. Every new model is sent, including one the chart's own parameters
    // rebuilt (a new width, say) without a new version.
    private ChartModel? _syncedModel;
    private ElementReference _wrapper;
    private IJSObjectReference? _module;
    private DotNetObjectReference<ChartInterop>? _interop;
    private bool _frameScheduled;
    private bool _disposed;
    private bool _syncing;
    private bool _parametersChanged;

    // What the stamped regions re-render on: the chart's parameters (its children), and anything but the tooltip (its
    // layers). The tooltip's state is part of the stamp of the layers that follow it.
    private long _parametersStamp;
    private long _contentStamp;
    private bool _contentChanged = true;

    private (long, string?) LayerStamp(bool followsTooltip, TooltipView view) => (_contentStamp, followsTooltip
        ? string.Join('|', view.IsActive, view.ActiveIndex, view.ActiveDataKey, view.ActiveGraphicalItemId, view.Coordinate?.X, view.Coordinate?.Y)
        : null);

    [Inject] private IJSRuntime JsRuntime { get; set; } = null!;

    /// <summary>The size a <see cref="ResponsiveContainer"/> gives the chart.</summary>
    [CascadingParameter] internal ResponsiveSize? ResponsiveSize { get; set; }

    /// <summary>The chart's width in pixels, when it isn't in a <see cref="ResponsiveContainer"/>.</summary>
    [Parameter] public double? Width { get; set; }

    /// <summary>The chart's height in pixels, when it isn't in a <see cref="ResponsiveContainer"/>.</summary>
    [Parameter] public double? Height { get; set; }

    /// <summary>The space around the plot area. Defaults to 5 on every side.</summary>
    [Parameter] public Margin? Margin { get; set; }

    /// <summary>
    /// Adds keyboard navigation and screen reader support: the chart is focusable, the arrow keys move the tooltip, and
    /// it's announced as an application.
    /// </summary>
    [Parameter] public bool AccessibilityLayer { get; set; } = true;

    [Parameter] public string? Class { get; set; }
    [Parameter] public string? Style { get; set; }

    /// <summary>The wrapper's id. Also seeds the ids of the chart's clip paths.</summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>The SVG's <c>&lt;title&gt;</c>, for assistive technology.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>The SVG's <c>&lt;desc&gt;</c>, for assistive technology.</summary>
    [Parameter] public string? Desc { get; set; }

    /// <summary>The chart's elements: axes, grid, series, tooltip, legend, and any SVG (like gradient <c>defs</c>).</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Any other attributes, for the SVG surface.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    internal ChartContext Context { get; } = new();

    private protected abstract ChartKind ChartKind { get; }
    private protected virtual TooltipEventType DefaultTooltipEventType => TooltipEventType.Axis;
    private protected virtual TooltipEventType[] ValidateTooltipEventTypes => [TooltipEventType.Axis];

    /// <summary>Copies the chart's own parameters into the context.</summary>
    private protected abstract void Configure(ChartContext context);

    private double ChartWidth => ResponsiveSize is { Width: > 0 } r ? r.Width : Width ?? 0;
    private double ChartHeight => ResponsiveSize is { Height: > 0 } r ? r.Height : Height ?? 0;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        Context.IsInteractive = RendererInfo.IsInteractive;
        // The browser draws the chart, once it has measured it. Until then (prerendering, say) the surface is empty, as
        // recharts draws nothing on the server, and rendered statically it stays empty: there's no browser to draw it.
        Context.Phase = AnimationPhase.Pending;
        Context.OnInvalidate = () =>
        {
            if (!_disposed)
            {
                _contentChanged = true;
                StateHasChanged();
            }
        };
        if (Id is not null)
        {
            Context.ChartId = Id;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        Context.ChartKind = ChartKind;
        Context.DefaultTooltipEventType = DefaultTooltipEventType;
        Context.ValidateTooltipEventTypes = ValidateTooltipEventTypes;
        Context.Margin = Margin ?? Charts.Margin.Default;
        Context.Width = ChartWidth;
        Context.Height = ChartHeight;
        Context.AccessibilityLayer = AccessibilityLayer;
        Configure(Context);
        // The chart's own parameters may have changed; recompute the layout on this render.
        _modelVersion = -1;
        _parametersChanged = true;
        _parametersStamp++;
        _contentChanged = true;
    }

    /// <summary>
    /// Whether the chart is waiting to draw: rendered on the server (prerendering, or statically, where it never
    /// draws), or interactive before the browser has measured it.
    /// </summary>
    private bool Measuring => Context.Phase == AnimationPhase.Pending;

    private ChartModel Model
    {
        get
        {
            if (_model is null || _modelVersion != Context.Version)
            {
                _model = ModelBuilder.Build(Context);
                _modelVersion = Context.Version;
            }
            return _model;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Context.RenderingChildren = false;
        if (_parametersChanged)
        {
            // The chart's parent re-rendered it; its children may have new options that arrived as new objects.
            _parametersChanged = false;
            if (Context.SoftChangePending)
            {
                Context.SoftChangePending = false;
                Context.Invalidate();
            }
        }
        else
        {
            Context.SoftChangePending = false;
        }
        if (!Context.IsInteractive || _disposed)
        {
            return;
        }
        // Animation frames don't need the browser module, so they don't wait for it to load.
        if (Context.AnyAnimationRunning)
        {
            ScheduleFrame();
        }
        // A chart in a container the browser hasn't measured yet waits for its real size before it animates, so it
        // animates once, at that size.
        if (_setup is null && ResponsiveSize is { Measured: false })
        {
            return;
        }
        // Renders can follow each other before the module has loaded; they all wait for the one controller.
        _setup ??= SetUpAsync();
        if (!await _setup)
        {
            return;
        }
        await SyncAsync();
    }

    private Task<bool>? _setup;

    private async Task<bool> SetUpAsync()
    {
        try
        {
            _module = await JsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            if (_disposed)
            {
                await ReleaseAsync();
                return false;
            }
            _interop = DotNetObjectReference.Create(new ChartInterop(this));
            Context.Controller = await _module.InvokeAsync<IJSObjectReference>("createChart", _wrapper, _interop);
            if (_disposed)
            {
                await ReleaseAsync();
                return false;
            }
            Context.PrefersReducedMotion = await Context.Controller.InvokeAsync<bool>("prefersReducedMotion");
            // Measure the text (and the legend) the layout needs first, laying out again with each answer, so the
            // chart is drawn once, where it ends.
            for (var pass = 0; pass < 4 && !_disposed; pass++)
            {
                // Laying the chart out (its ticks included) notes the text it hasn't measured yet.
                var model = Model;
                BuildLayers(model, TooltipLogic.Compute(Context, model));
                var version = Context.Version;
                await SyncAsync(redraw: false);
                if (Context.Version == version && !Context.HasPendingMeasurements)
                {
                    break;
                }
            }
            if (_disposed)
            {
                return false;
            }
            // The browser can animate now: redraw the series at their targets, which charts.js animates toward.
            Context.Phase = AnimationPhase.Live;
            Context.Invalidate();
            return true;
        }
        catch (Exception e) when (IsGone(e) || e is JSException)
        {
            // Without the browser module there's nothing to animate with: draw the series where they end.
            Context.Phase = AnimationPhase.Static;
            Context.Invalidate();
            return false;
        }
    }

    private static bool IsGone(Exception e) => e is JSDisconnectedException or TaskCanceledException or ObjectDisposedException;

    private void ScheduleFrame()
    {
        if (_frameScheduled || _disposed)
        {
            return;
        }
        _frameScheduled = true;
        _ = RunFrameAsync();
    }

    private async Task RunFrameAsync()
    {
        await Task.Delay(16);
        _frameScheduled = false;
        if (!_disposed)
        {
            await InvokeAsync(() =>
            {
                _contentChanged = true;
                StateHasChanged();
            });
        }
    }

    /// <summary>Sends the layout to the browser and takes back what it measured.</summary>
    private async Task SyncAsync(bool redraw = true)
    {
        if (Context.Controller is not { } controller || _syncing || _model is null)
        {
            return;
        }
        var needsSync = !ReferenceEquals(_syncedModel, _model) || Context.HasPendingMeasurements;
        if (!needsSync)
        {
            return;
        }
        _syncing = true;
        try
        {
            var pending = Context.TakePendingMeasurements();
            var payload = new SyncPayload
            {
                Measure = [.. pending.Select(p => new MeasureRequest { Text = p.Text, FontKey = p.FontKey })],
                FontKeys = [.. Context.KnownFontKeys.Concat(pending.Select(p => p.FontKey)).Where(k => k.Length > 0).Distinct()],
                AutoYAxes = [.. Context.All<YAxis>().Where(y => y.Width.IsAuto).Select(y => AxisKind.YAxis.Name() + ":" + y.YAxisId)],
                Hit = BuildHitModel(_model),
                Tooltip = BuildTooltipSettings(),
            };
            _syncedModel = _model;
            // As JSON nodes: JS interop converts other types by reflection, which can't convert double[] under Native AOT.
            var answer = await controller.InvokeAsync<JsonNode?>("sync", JsonSerializer.SerializeToNode(payload, SyncJson.Default.SyncPayload));
            var result = answer.Deserialize(SyncJson.Default.SyncResult);
            if (_disposed || result is null)
            {
                return;
            }
            var changed = false;
            if (result.Fonts is not null)
            {
                foreach (var (key, font) in result.Fonts)
                {
                    changed |= Context.SetFont(key, font);
                }
            }
            if (result.Sizes is not null)
            {
                for (var i = 0; i < pending.Count && i < result.Sizes.Length; i++)
                {
                    var size = result.Sizes[i];
                    Context.SetTextSize(pending[i].Text, pending[i].FontKey, size.Length > 0 ? size[0] : 0, size.Length > 1 ? size[1] : 0);
                }
                changed |= pending.Count > 0;
            }
            if (result.YAxisWidths is not null)
            {
                foreach (var axis in Context.All<YAxis>().Where(y => y.Width.IsAuto))
                {
                    if (result.YAxisWidths.TryGetValue(AxisKind.YAxis.Name() + ":" + axis.YAxisId, out var measured))
                    {
                        var hasLabel = measured.Length > 1 && measured[1] > 0;
                        var width = Math.Round(measured[0] + axis.TickSize + axis.TickMargin + (measured.Length > 1 ? measured[1] : 0) + (hasLabel ? 5 : 0));
                        if (axis.MeasuredWidth is not { } current || Math.Round(current) != width)
                        {
                            axis.MeasuredWidth = width;
                            changed = true;
                        }
                    }
                }
            }
            if (result.Legend is { Length: 2 } legend && (legend[0], legend[1]) != Context.LegendSize)
            {
                Context.LegendSize = (legend[0], legend[1]);
                changed = true;
            }
            if (changed && redraw)
            {
                Context.Invalidate();
            }
            else if (changed)
            {
                Context.Touch();
            }
        }
        catch (Exception e) when (IsGone(e) || e is JSException)
        {
            // The browser side is gone or failed; the chart keeps its server-side layout.
        }
        finally
        {
            _syncing = false;
        }
        // A render during the sync (its own redraw, on WebAssembly) couldn't sync its layout.
        await SyncAsync(redraw);
    }

    private HitModel BuildHitModel(ChartModel model)
    {
        var ticks = model.TooltipTicks ?? [];
        var range = model.TooltipAxis?.Range is { } r
            ? model.TooltipAxis.Settings.Reversed ? new[] { r.R1, r.R0 } : new[] { r.R0, r.R1 }
            : null;
        return new HitModel
        {
            EventType = TooltipLogic.EventType(Context) == TooltipEventType.Axis ? "axis" : "item",
            Trigger = Context.All<Tooltip>().FirstOrDefault()?.Trigger == TooltipTrigger.Click ? "click" : "hover",
            Layout = Context.Layout.ToString().ToLowerInvariant(),
            Offset = [model.Offset.Left, model.Offset.Top, model.Offset.Width, model.Offset.Height],
            Ticks = [.. ticks.Select(t => new[] { t.Index, t.Coordinate })],
            AxisType = model.TooltipAxis?.Settings.Kind.Name(),
            Range = range,
            Polar = model.PolarViewBox is { } p ? [p.Cx, p.Cy, p.InnerRadius, p.OuterRadius, p.StartAngle, p.EndAngle] : null,
            AccessibilityLayer = AccessibilityLayer,
        };
    }

    private TooltipSettingsPayload? BuildTooltipSettings()
    {
        var tooltip = Context.All<Tooltip>().FirstOrDefault();
        if (tooltip is null || _model is null)
        {
            return null;
        }
        return new TooltipSettingsPayload
        {
            Offset = tooltip.Offset,
            AllowEscapeX = tooltip.AllowEscapeViewBox.X,
            AllowEscapeY = tooltip.AllowEscapeViewBox.Y,
            ReverseX = tooltip.ReverseDirection.X,
            ReverseY = tooltip.ReverseDirection.Y,
            PositionX = tooltip.Position?.X,
            PositionY = tooltip.Position?.Y,
            UseTranslate3D = tooltip.UseTranslate3D,
            Animate = tooltip.IsAnimationActive switch
            {
                AnimationMode.Off => false,
                AnimationMode.On => true,
                _ => !Context.PrefersReducedMotion,
            },
            Duration = tooltip.AnimationDuration,
            Easing = tooltip.AnimationEasing switch
            {
                AnimationEasing.Linear => "linear",
                AnimationEasing.EaseIn => "ease-in",
                AnimationEasing.EaseOut => "ease-out",
                AnimationEasing.EaseInOut => "ease-in-out",
                _ => "ease",
            },
            ViewBox = [_model.Offset.Left, _model.Offset.Top, _model.Offset.Width, _model.Offset.Height],
        };
    }

    internal void OnAxisPointer(bool click, int? index, double x, double y)
    {
        var interaction = click ? Context.Tooltip.AxisClick : Context.Tooltip.AxisHover;
        if (index is null)
        {
            if (interaction is { Active: false, Index: null })
            {
                return;
            }
            interaction.Set(false, null, interaction.Coordinate);
        }
        else
        {
            interaction.Set(true, index.Value.ToString(CultureInfo.InvariantCulture), new ChartPoint(x, y));
        }
        StateHasChanged();
    }

    internal void OnItemPointer(bool click, string? itemId, int index)
    {
        var interaction = click ? Context.Tooltip.ItemClick : Context.Tooltip.ItemHover;
        if (itemId is null)
        {
            if (!interaction.Active)
            {
                return;
            }
            interaction.Set(false, null, interaction.Coordinate);
            StateHasChanged();
            return;
        }
        var model = Model;
        var source = model.TooltipSources.FirstOrDefault(s => s.Element.SeriesId == itemId);
        var coordinate = source?.Position?.Invoke(index);
        if (coordinate is null)
        {
            var bar = model.Bars.FirstOrDefault(b => b.Element.SeriesId == itemId);
            var rect = bar?.Rects.FirstOrDefault(r => r.OriginalDataIndex == index);
            coordinate = rect?.TooltipPosition;
        }
        interaction.Set(true, index.ToString(CultureInfo.InvariantCulture), coordinate, source?.DataKey?.Name, itemId);
        StateHasChanged();
    }

    internal void OnKeyboard(string action)
    {
        if (TooltipLogic.HandleKeyboard(Context, Model, action))
        {
            StateHasChanged();
        }
    }

    internal void OnLegendSize(double width, double height)
    {
        if ((width, height) != Context.LegendSize)
        {
            Context.LegendSize = (width, height);
            Context.Invalidate();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        await ReleaseAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>Lets go of the browser side. Setting up calls it too, for what arrives after the chart was disposed.</summary>
    private async Task ReleaseAsync()
    {
        try
        {
            if (Context.Controller is { } controller)
            {
                Context.Controller = null;
                await controller.InvokeVoidAsync("dispose");
                await controller.DisposeAsync();
            }
            if (_module is { } module)
            {
                _module = null;
                await module.DisposeAsync();
            }
        }
        catch (Exception e) when (IsGone(e) || e is JSException)
        {
            // Already gone.
        }
        _interop?.Dispose();
    }
}

/// <summary>The browser's callbacks into a chart.</summary>
internal sealed class ChartInterop(ChartBase chart)
{
    [JSInvokable]
    public void AxisPointer(bool click, int? index, double x, double y) => chart.OnAxisPointer(click, index, x, y);

    [JSInvokable]
    public void ItemPointer(bool click, string? itemId, int index) => chart.OnItemPointer(click, itemId, index);

    [JSInvokable]
    public void Keyboard(string action) => chart.OnKeyboard(action);

    [JSInvokable]
    public void LegendSize(double width, double height) => chart.OnLegendSize(width, height);
}

internal sealed class MeasureRequest
{
    public string Text { get; set; } = "";
    public string FontKey { get; set; } = "";
}

internal sealed class HitModel
{
    public string EventType { get; set; } = "axis";
    public string Trigger { get; set; } = "hover";
    public string Layout { get; set; } = "horizontal";
    public double[] Offset { get; set; } = [];
    public double[][] Ticks { get; set; } = [];
    public string? AxisType { get; set; }
    public double[]? Range { get; set; }
    public double[]? Polar { get; set; }
    public bool AccessibilityLayer { get; set; }
}

internal sealed class TooltipSettingsPayload
{
    public double Offset { get; set; }
    public bool AllowEscapeX { get; set; }
    public bool AllowEscapeY { get; set; }
    public bool ReverseX { get; set; }
    public bool ReverseY { get; set; }
    public double? PositionX { get; set; }
    public double? PositionY { get; set; }
    [JsonPropertyName("useTranslate3d")] public bool UseTranslate3D { get; set; }
    public bool Animate { get; set; }
    public double Duration { get; set; }
    public string Easing { get; set; } = "ease";
    public double[] ViewBox { get; set; } = [];
}

internal sealed class SyncPayload
{
    public MeasureRequest[] Measure { get; set; } = [];
    public string[] FontKeys { get; set; } = [];
    public string[] AutoYAxes { get; set; } = [];
    public HitModel? Hit { get; set; }
    public TooltipSettingsPayload? Tooltip { get; set; }
}

internal sealed class SyncResult
{
    public double[][]? Sizes { get; set; }
    public IReadOnlyDictionary<string, string>? Fonts { get; set; }
    public IReadOnlyDictionary<string, double[]>? YAxisWidths { get; set; }
    public double[]? Legend { get; set; }
}

/// <summary>Converts what a chart and charts.js exchange, with code generated at build time.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SyncPayload))]
[JsonSerializable(typeof(SyncResult))]
internal sealed partial class SyncJson : JsonSerializerContext;

/// <summary>The size a <see cref="ResponsiveContainer"/> measured, cascaded to its chart; <paramref name="Measured"/> is
/// false while it's the initial one.</summary>
internal sealed record ResponsiveSize(double Width, double Height, bool Measured = true);
