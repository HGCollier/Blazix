using JetBrains.Annotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace Blazix.Primitives;

/// <summary>
/// Whether a CSS media query matches, kept up to date:
/// <c>&lt;MediaQuery Query="(min-width: 768px)" Context="desktop"&gt;...&lt;/MediaQuery&gt;</c>.
/// Until the browser has answered (and while prerendering), <see cref="DefaultMatches"/> applies.
/// </summary>
[PublicAPI]
public sealed class MediaQuery : ComponentBase, IAsyncDisposable
{
    private JsWatch<MediaQueryInterop>? _watch;
    private string? _watching;
    private bool? _matches;

    [Inject] private IJSRuntime JsRuntime { get; set; } = null!;

    /// <summary>The media query, e.g. <c>(prefers-reduced-motion: reduce)</c>.</summary>
    [Parameter, EditorRequired] public string Query { get; set; } = "";

    /// <summary>What to assume before the browser answers. Defaults to false.</summary>
    [Parameter] public bool DefaultMatches { get; set; }

    /// <summary>Renders with whether the query matches.</summary>
    [Parameter] public RenderFragment<bool>? ChildContent { get; set; }

    /// <summary>Called when the answer changes.</summary>
    [Parameter] public EventCallback<bool> MatchesChanged { get; set; }

    /// <summary>Whether the query matches (or <see cref="DefaultMatches"/> before the browser answered).</summary>
    public bool Matches => _matches ?? DefaultMatches;

    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent?.Invoke(Matches));

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_watching == Query)
        {
            return;
        }
        _watching = Query;
        _watch ??= new JsWatch<MediaQueryInterop>(JsRuntime, new MediaQueryInterop(this));
        await _watch.StartAsync("watchMediaQuery", Query);
    }

    internal Task ChangedAsync(bool matches) => InvokeAsync(async () =>
    {
        if (_matches == matches)
        {
            return;
        }
        _matches = matches;
        await MatchesChanged.InvokeAsync(matches);
        StateHasChanged();
    });

    public ValueTask DisposeAsync() => _watch?.DisposeAsync() ?? ValueTask.CompletedTask;
}

internal sealed class MediaQueryInterop(MediaQuery owner)
{
    [JSInvokable]
    public Task Changed(bool matches) => owner.ChangedAsync(matches);
}
