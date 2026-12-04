using Blazix.Charts.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace Blazix.Charts;

/// <summary>
/// Sizes a chart to its container, and keeps it sized as the container resizes (<c>ResponsiveContainer</c> in recharts).
/// Until it has measured (while prerendering, say) it uses <see cref="InitialDimension"/>, and renders nothing without one.
/// Rendered only on the server (static rendering), it never measures: the chart is laid out at
/// <see cref="InitialDimension"/> and scales to fit the container.
/// </summary>
public sealed class ResponsiveContainer : ComponentBase, IAsyncDisposable
{
    private ElementReference _element;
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

    /// <summary>
    /// The size to render at before the container is measured, so the chart prerenders. With static rendering, the size
    /// the chart is laid out at before it scales to fit, text included.
    /// </summary>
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
            _containerWidth = InitialDimension?.Width ?? -1;
            _containerHeight = InitialDimension?.Height ?? -1;
        }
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
            builder.AddContent(0, ChildContent);
            return;
        }
        if (!Width.IsPercent && !Height.IsPercent)
        {
            var (fixedWidth, fixedHeight) = Calculate(null, null);
            if (fixedWidth is > 0 && fixedHeight is > 0)
            {
                Cascade(builder, 1, fixedWidth.Value, fixedHeight.Value, measured: true);
                return;
            }
        }
        var (width, height) = Calculate(_containerWidth, _containerHeight);
        // Rendered only on the server, nothing will measure the container: the chart scales to fit it instead.
        var fit = !RendererInfo.IsInteractive && AssignedRenderMode is null && width is > 0 && height is > 0;
        var style =$"{(string.IsNullOrEmpty(Style) ? "" : Style.TrimEnd(';') + "; ")}width: {Css(Width)}; height: {Css(Height)}; min-width: {(MinWidth is { } mw ? Css(mw) : "0")};"
            + (MinHeight is { } mh ? $" min-height: {Css(mh)};" : "")
            + (MaxHeight is { } mx ? $" max-height: {JsNumber.Format(mx)}px;" : "");
        var inner = fit ? "width: 100%; height: 100%;" : (Width.IsPercent, Height.IsPercent) switch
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
        if (width is > 0 && height is > 0)
        {
            // Until the browser has measured the container the size is the initial one, and the chart waits to animate.
            Cascade(builder, 9, width.Value, height.Value, _measured || !RendererInfo.IsInteractive, fit);
        }
        builder.CloseElement();
        builder.CloseElement();
    }

    private void Cascade(RenderTreeBuilder builder, int sequence, double width, double height, bool measured, bool fit = false)
    {
        builder.OpenComponent<CascadingValue<ResponsiveSize>>(sequence);
        builder.AddComponentParameter(sequence + 1, "Value", new ResponsiveSize(width, height, measured, fit));
        builder.AddComponentParameter(sequence + 2, "ChildContent", ChildContent);
        builder.CloseComponent();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || Parent is { Width: > 0, Height: > 0 } || !RendererInfo.IsInteractive || _element.Context is null)
        {
            return;
        }
        try
        {
            _module = await JsRuntime.InvokeAsync<IJSObjectReference>("import", "./_content/Blazix.Charts/charts.js");
            _self = DotNetObjectReference.Create(this);
            _observer = await _module.InvokeAsync<IJSObjectReference>("observeSize", _element, _self, Debounce);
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
        if (_disposed || (_measured && w == _containerWidth && h == _containerHeight))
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
        try
        {
            if (_observer is not null)
            {
                await _observer.InvokeVoidAsync("dispose");
                await _observer.DisposeAsync();
            }
            if (_module is not null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (Exception e) when (e is JSDisconnectedException or TaskCanceledException or ObjectDisposedException or JSException)
        {
            // Already gone.
        }
        _self?.Dispose();
    }
}
