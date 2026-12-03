using Microsoft.AspNetCore.Components;

namespace Blazix.Charts;

/// <summary>
/// A part of a chart's markup that re-renders only when its <see cref="Stamp"/> changes. The chart re-renders on every
/// tooltip move; its layers that don't depend on the tooltip keep their stamp then, so Blazor skips rebuilding and
/// diffing them (and the chart's child elements).
/// It is an implementation detail of the charts, public only so their markup can use it.
/// </summary>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public sealed class StampedRegion : IComponent
{
    private RenderHandle _handle;
    private bool _rendered;
    private readonly RenderFragment _render;

    public StampedRegion()
    {
        _render = builder => ChildContent?.Invoke(builder);
    }

    /// <summary>A value that changes whenever the content would render differently.</summary>
    [Parameter]
    public object? Stamp { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    public void Attach(RenderHandle renderHandle) => _handle = renderHandle;

    public Task SetParametersAsync(ParameterView parameters)
    {
        object? stamp = null;
        RenderFragment? content = null;
        foreach (var parameter in parameters)
        {
            switch (parameter.Name)
            {
                case nameof(Stamp):
                    stamp = parameter.Value;
                    break;
                case nameof(ChildContent):
                    content = (RenderFragment?)parameter.Value;
                    break;
            }
        }
        if (_rendered && Equals(stamp, Stamp))
        {
            return Task.CompletedTask;
        }
        Stamp = stamp;
        ChildContent = content;
        _rendered = true;
        _handle.Render(_render);
        return Task.CompletedTask;
    }
}
