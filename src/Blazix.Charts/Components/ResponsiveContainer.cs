using Blazix.Charts.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace Blazix.Charts;

/// <summary>
/// Sizes a chart to its container, and keeps it sized as the container resizes (<c>ResponsiveContainer</c> in recharts).
/// Until it has measured (while prerendering, say) it uses <see cref="InitialDimension"/>, and renders nothing without one.
/// Rendered statically, it renders no chart: nothing will measure the container, and charts are drawn in the browser.
/// </summary>
public sealed class ResponsiveContainer : ComponentBase, IAsyncDisposable
{
    // The container's div, or none while the size doesn't depend on it, and the one the browser observes.
    private ElementReference _element;
    private ElementReference _observed;
    private IJSObjectReference? _module;
    private IJSObjectReference? _observer;
    private DotNetObjectReference<ResponsiveContainer>? _self;
    private double _containerWidth = -1;
    private double _containerHeight = -1;
    private bool _initialized;
    private bool _measured;
    private bool _disposed;

    [Inject] private IJSRuntime JsRuntime { get; set; } = null!;

    [CascadingParameter] internal ResponsiveSize? Parent { get; set; }

    /// <summary>Pixels, or a percentage of the parent's width. Defaults to 100%.</summary>
    [Parameter] public Length Width { get; set; } = "100%";

    /// <summary>Pixels, or a percentage of the parent's height. Defaults to 100%.</summary>
    [Parameter] public Length Height { get; set; } = "100%";

    /// <summary>Width ÷ height: the height follows the width.</summary>
    [Parameter] public double? Aspect { get; set; }

    [Parameter] public Length? MinWidth { get; set; }
    [Parameter] public Length? MinHeight { get; set; }
    [Parameter] public double? MaxHeight { get; set; }

    /// <summary>The size the chart takes until the container is measured, while prerendering, say.</summary>
    [Parameter] public ChartSize? InitialDimension { get; set; }

    /// <summary>Waits this many milliseconds after a resize before redrawing.</summary>
    [Parameter] public int Debounce { get; set; }

    [Parameter] public string? Id { get; set; }
    [Parameter] public string? Class { get; set; }
    [Parameter] public string? Style { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Called with the container's new size.</summary>
    [Parameter] public EventCallback<ChartSize> OnResize { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!_initialized)
        {
            _initialized = true;
            ResetSize();
        }
    }

    private void ResetSize()
    {
        _measured = false;
        _containerWidth = InitialDimension?.Width ?? -1;
        _containerHeight = InitialDimension?.Height ?? -1;
    }

    private (double? Width, double? Height) Calculate(double? containerWidth, double? containerHeight)
    {
        var width = Width.IsPercent ? containerWidth : JsNumber.ToNumber(Width.Raw);
        var height = Height.IsPercent ? containerHeight : JsNumber.ToNumber(Height.Raw);
        if (Aspect is > 0 and var aspect)
        {
            if (width is > 0)
            {
                height = width / aspect;
            }
            else if (height is > 0)
            {
                width = height * aspect;
            }
            if (MaxHeight is { } max && height > max)
            {
                height = max;
            }
        }
        return (width, height);
    }

    private static string Css(Length length) => length.IsPercent ? length.Raw.ToString()! : $"{length}px";

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Parent is { Width: > 0, Height: > 0 })
        {
            _element = default;
            builder.AddContent(0, ChildContent);
            return;
        }
        if (!Width.IsPercent && !Height.IsPercent)
        {
            var (fixedWidth, fixedHeight) = Calculate(null, null);
            if (fixedWidth is > 0 && fixedHeight is > 0)
            {
                _element = default;
                Cascade(builder, 1, fixedWidth.Value, fixedHeight.Value, measured: true);
                return;
            }
        }
        var (width, height) = Calculate(_containerWidth, _containerHeight);
        var style = $"{(string.IsNullOrEmpty(Style) ? "" : Style.TrimEnd(';') + "; ")}width: {Css(Width)}; height: {Css(Height)}; min-width: {(MinWidth is { } mw ? Css(mw) : "0")};"
            + (MinHeight is { } mh ? $" min-height: {Css(mh)};" : "")
            + (MaxHeight is { } mx ? $" max-height: {JsNumber.Format(mx)}px;" : "");
        var inner = (Width.IsPercent, Height.IsPercent) switch
        {
            (true, true) => "width: 0; height: 0; overflow: visible;",
            (true, false) => "width: 0; overflow-x: visible;",
            (false, true) => "height: 0; overflow-y: visible;",
            _ => null,
        };
        builder.OpenElement(2, "div");
        builder.AddAttribute(3, "id", Id);
        builder.AddAttribute(4, "class", Classes.Join("recharts-responsive-container", Class));
        builder.AddAttribute(5, "style", style);
        builder.AddElementReferenceCapture(6, e => _element = e);
        builder.OpenElement(7, "div");
        builder.AddAttribute(8, "style", inner);
        // Rendered statically, nothing will ever measure the container or draw a chart in it, so there's no chart.
        if (width is > 0 && height is > 0 && (RendererInfo.IsInteractive || AssignedRenderMode is not null))
        {
            // Until the browser has measured the container the size is the initial one, and the chart waits to animate.
            Cascade(builder, 9, width.Value, height.Value, _measured || !RendererInfo.IsInteractive);
        }
        builder.CloseElement();
        builder.CloseElement();
    }

    private void Cascade(RenderTreeBuilder builder, int sequence, double width, double height, bool measured)
    {
        builder.OpenComponent<CascadingValue<ResponsiveSize>>(sequence);
        builder.AddComponentParameter(sequence + 1, "Value", new ResponsiveSize(width, height, measured));
        builder.AddComponentParameter(sequence + 2, "ChildContent", ChildContent);
        builder.CloseComponent();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var element = _element;
        if (!RendererInfo.IsInteractive || element.Id == _observed.Id)
        {
            return;
        }
        _observed = element;
        if (element.Context is null)
        {
            ResetSize();
        }
        try
        {
            await StopObservingAsync();
            if (element.Context is null)
            {
                return;
            }
            _module ??= await JsRuntime.InvokeAsync<IJSObjectReference>("import", "./_content/Blazix.Charts/charts.js");
            if (_disposed)
            {
                await ReleaseAsync();
                return;
            }
            _self ??= DotNetObjectReference.Create(this);
            var observer = await _module.InvokeAsync<IJSObjectReference>("observeSize", element, _self, Debounce);
            if (_disposed || element.Id != _observed.Id)
            {
                await StopAsync(observer);
            }
            else
            {
                _observer = observer;
            }
        }
        catch (Exception e) when (e is JSDisconnectedException or TaskCanceledException or ObjectDisposedException or JSException)
        {
            // The circuit went away, or the browser module failed, before the container could be observed: the
            // initial size is the one the chart keeps.
            if (!_disposed && e is JSException)
            {
                _measured = true;
                StateHasChanged();
            }
        }
    }

    /// <summary>Called by the browser with the container's size.</summary>
    [JSInvokable]
    public async Task Resize(double width, double height)
    {
        var w = Math.Round(width);
        var h = Math.Round(height);
        if (_disposed || _element.Context is null || (_measured && w == _containerWidth && h == _containerHeight))
        {
            return;
        }
        _measured = true;
        _containerWidth = w;
        _containerHeight = h;
        StateHasChanged();
        await OnResize.InvokeAsync(new ChartSize(width, height));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        await ReleaseAsync();
    }

    private async Task StopObservingAsync()
    {
        if (_observer is { } observer)
        {
            _observer = null;
            await StopAsync(observer);
        }
    }

    private static async Task StopAsync(IJSObjectReference observer)
    {
        await observer.InvokeVoidAsync("dispose");
        await observer.DisposeAsync();
    }

    /// <summary>Lets go of the browser side, including what arrives after the container was disposed.</summary>
    private async Task ReleaseAsync()
    {
        try
        {
            await StopObservingAsync();
            if (_module is { } module)
            {
                _module = null;
                await module.DisposeAsync();
            }
        }
        catch (Exception e) when (e is JSDisconnectedException or TaskCanceledException or ObjectDisposedException or JSException)
        {
            // Already gone.
        }
        _self?.Dispose();
    }
}
