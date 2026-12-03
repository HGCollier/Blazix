using Blazix.Charts.Engine;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Blazix.Charts;

/// <summary>
/// A part of a chart that describes what to draw (an axis, a series, the tooltip) rather than drawing it where it's
/// written: it registers with the chart, which lays everything out and renders the SVG in recharts' order.
/// </summary>
public abstract class ChartElement : ComponentBase, IDisposable
{
    private bool _registered;

    [CascadingParameter] internal ChartContext? Chart { get; set; }

    private readonly ParameterSnapshot _snapshot = new();

    /// <summary>The order the chart's elements registered in, which decides drawing order within a layer.</summary>
    internal long Order { get; private set; }

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        // The chart re-renders its children on every redraw; only a real change in parameters should redraw it again.
        var changed = _snapshot.Update(parameters);
        parameters.SetParameterProperties(this);
        if (Chart is not null)
        {
            if (!_registered)
            {
                _registered = true;
                Order = Chart.NextOrder();
                Chart.Register(this);
                Chart.Invalidate();
            }
            else if (changed == ParameterChange.Real)
            {
                Chart.Invalidate();
            }
            else if (changed == ParameterChange.Soft)
            {
                Chart.SoftInvalidate();
            }
        }
        if (changed != ParameterChange.None)
        {
            StateHasChanged();
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // Renders nothing where it's written: the chart draws it.
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Unregisters from the chart.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing && _registered && Chart is not null)
        {
            _registered = false;
            Chart.Unregister(this);
            Chart.Invalidate();
        }
    }
}

/// <summary>A chart element that holds <see cref="Label"/>, <see cref="LabelList"/> and <see cref="Cell"/> children.</summary>
public abstract class ChartElementWithChildren : ChartElement, IChildHost
{
    private readonly List<Label> _labels = [];
    private readonly List<LabelList> _labelLists = [];
    private readonly List<Cell> _cells = [];

    /// <summary><see cref="Label"/>, <see cref="LabelList"/> and <see cref="Cell"/> elements.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    internal IReadOnlyList<Label> Labels => _labels;
    internal IReadOnlyList<LabelList> LabelLists => _labelLists;
    internal IReadOnlyList<Cell> Cells => _cells;

    void IChildHost.Add(object child)
    {
        switch (child)
        {
            case Label label:
                _labels.Add(label);
                break;
            case LabelList list:
                _labelLists.Add(list);
                break;
            case Cell cell:
                _cells.Add(cell);
                break;
        }
        Chart?.Invalidate();
    }

    void IChildHost.Remove(object child)
    {
        switch (child)
        {
            case Label label:
                _labels.Remove(label);
                break;
            case LabelList list:
                _labelLists.Remove(list);
                break;
            case Cell cell:
                _cells.Remove(cell);
                break;
        }
        Chart?.Invalidate();
    }

    void IChildHost.Changed(bool soft)
    {
        if (soft)
        {
            Chart?.SoftInvalidate();
        }
        else
        {
            Chart?.Invalidate();
        }
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (ChildContent is null)
        {
            return;
        }
        builder.OpenComponent<CascadingValue<IChildHost>>(0);
        builder.AddComponentParameter(1, "Value", this);
        builder.AddComponentParameter(2, "IsFixed", true);
        builder.AddComponentParameter(3, "ChildContent", ChildContent);
        builder.CloseComponent();
    }
}

/// <summary>Something that collects <see cref="Label"/>, <see cref="LabelList"/> and <see cref="Cell"/> children.</summary>
internal interface IChildHost
{
    void Add(object child);
    void Remove(object child);
    void Changed(bool soft);
}

/// <summary>A child of a series or axis: a <see cref="Label"/>, <see cref="LabelList"/> or <see cref="Cell"/>.</summary>
public abstract class ChartChild : ComponentBase, IDisposable
{
    private bool _added;

    private readonly ParameterSnapshot _snapshot = new();

    [CascadingParameter] internal IChildHost? Host { get; set; }

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        var changed = _snapshot.Update(parameters);
        parameters.SetParameterProperties(this);
        if (Host is not null)
        {
            if (!_added)
            {
                _added = true;
                Host.Add(this);
            }
            else if (changed != ParameterChange.None)
            {
                Host.Changed(changed == ParameterChange.Soft);
            }
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // Renders nothing where it's written: its series or axis draws it.
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Leaves its series or axis.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing && _added)
        {
            _added = false;
            Host?.Remove(this);
        }
    }
}

/// <summary>How a component's parameters changed since it last got them.</summary>
internal enum ParameterChange
{
    None,

    /// <summary>
    /// Only objects were replaced by others: a chart's markup recreates its inline arrays, options and lambdas every
    /// time the chart renders it, so these may be the same values again.
    /// </summary>
    Soft,

    /// <summary>A value changed, a parameter was added or removed, or the component is new.</summary>
    Real,
}

/// <summary>Remembers a component's last parameters, to tell a real change from the same values passed again.</summary>
internal sealed class ParameterSnapshot
{
    private Dictionary<string, object?>? _last;

    public ParameterChange Update(ParameterView parameters)
    {
        var next = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var p in parameters)
        {
            next[p.Name] = p.Value;
        }
        var result = ParameterChange.None;
        if (_last is null || _last.Count != next.Count)
        {
            result = ParameterChange.Real;
        }
        else
        {
            foreach (var (key, value) in next)
            {
                if (!_last.TryGetValue(key, out var old))
                {
                    result = ParameterChange.Real;
                    break;
                }
                var change = Compare(old, value);
                if (change > result)
                {
                    result = change;
                }
            }
        }
        _last = next;
        return result;
    }

    private static ParameterChange Compare(object? a, object? b)
    {
        if (ReferenceEquals(a, b))
        {
            return ParameterChange.None;
        }
        if (a is null || b is null)
        {
            return ParameterChange.Real;
        }
        if (a.GetType().IsValueType || a is string)
        {
            return a.Equals(b) ? ParameterChange.None : ParameterChange.Real;
        }
        if (a is System.Collections.IEnumerable ea && b is System.Collections.IEnumerable eb)
        {
            var la = ea.Cast<object?>().ToList();
            var lb = eb.Cast<object?>().ToList();
            if (la.Count != lb.Count)
            {
                return ParameterChange.Real;
            }
            var worst = ParameterChange.None;
            for (var i = 0; i < la.Count; i++)
            {
                var change = Compare(la[i], lb[i]);
                if (change > worst)
                {
                    worst = change;
                }
            }
            return worst;
        }
        return a.Equals(b) ? ParameterChange.None : ParameterChange.Soft;
    }
}
