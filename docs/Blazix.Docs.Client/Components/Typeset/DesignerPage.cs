using Blazix.Docs.Components.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;

namespace Blazix.Docs.Components.Typeset;

/// <summary>
/// What the typeset builder and the create page share: the choices, which the URL keeps, their undo history and locks, and
/// the frame that shows them, which typeset.js keeps in step.
/// </summary>
public abstract class DesignerPage<TParams> : ComponentBase, IAsyncDisposable where TParams : class, IEquatable<TParams>
{
    protected const string RootClasses =
        "relative z-10 flex min-h-0 flex-1 flex-col overflow-hidden bg-linear-to-b from-background to-surface/40 dark:bg-background dark:bg-none " +
        "[--customizer-width:--spacing(48)] [--gap:--spacing(4)] md:[--gap:--spacing(6)] 2xl:[--customizer-width:--spacing(56)]";

    protected const string DesignerClasses =
        "flex min-h-0 flex-1 flex-col items-start gap-(--gap) p-(--gap) pt-[calc(var(--gap)*0.25)] md:flex-row-reverse";

    private readonly List<TParams> _history = [];
    private readonly HashSet<string> _locks = [];
    private int _index;
    private bool _disposed;
    private IJSObjectReference? _module;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<DesignerPage<TParams>>? _self;

    [Inject] private IJSRuntime JsRuntime { get; set; } = null!;

    [Inject] private NavigationManager Navigation { get; set; } = null!;

    [Inject] private SiteScript Site { get; set; } = null!;

    /// <summary>The page's choices.</summary>
    protected TParams Params { get; private set; } = null!;

    /// <summary>The frame's address, which changes only with its page: messages bring the frame the other choices, without a reload.</summary>
    protected string FrameUrl { get; private set; } = "";

    /// <summary>The frame, for its <c>@ref</c>.</summary>
    protected ElementReference Frame { get; set; }

    protected bool IsMobile { get; set; }

    protected bool IsMac { get; private set; }

    protected bool CanUndo => _index > 0;

    protected bool CanRedo => _index < _history.Count - 1;

    /// <summary>The page's own path, e.g. "/typeset".</summary>
    protected abstract string Path { get; }

    /// <summary>The params a URL's query gives.</summary>
    protected abstract TParams Parse(Func<string, string?> query);

    /// <summary>The query string that keeps the params.</summary>
    protected abstract string Query(TParams p);

    /// <summary>The params as the frame takes them.</summary>
    protected abstract Dictionary<string, string> Values(TParams p);

    /// <summary>The path of the page the frame shows.</summary>
    protected abstract string FramePath(TParams p);

    /// <summary>The fonts the params name.</summary>
    protected abstract IEnumerable<TypesetFont> Fonts(TParams p);

    /// <summary>The address of the frame's page with the params.</summary>
    protected string PreviewUrl(TParams p) => FramePath(p) + Query(p);

    protected override void OnInitialized()
    {
        Params = ParseUrl();
        _history.Add(Params);
        FrameUrl = PreviewUrl(Params);
        Navigation.LocationChanged += OnLocationChanged;
    }

    private TParams ParseUrl()
    {
        var query = new Uri(Navigation.Uri).Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .GroupBy(parts => Uri.UnescapeDataString(parts[0]))
            .ToDictionary(group => group.Key, group => Uri.UnescapeDataString(group.First().ElementAtOrDefault(1) ?? ""));
        return Parse(query.GetValueOrDefault);
    }

    // A link to this page while it's open, or the browser's back button: the same instance stays, with the new URL's choices.
    private void OnLocationChanged(object? sender, LocationChangedEventArgs e) => InvokeAsync(() =>
    {
        if (!_disposed && DocsNav.CurrentPath(Navigation) == Path)
        {
            Commit(ParseUrl());
            StateHasChanged();
        }
    });

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }
        // The reader can leave the page during any of these calls.
        _module = await JsRuntime.InvokeAsync<IJSObjectReference>("import", "./" + Assets["typeset.js"]);
        if (_disposed)
        {
            await ReleaseAsync();
            return;
        }
        _self = DotNetObjectReference.Create(this);
        _handle = await _module.InvokeAsync<IJSObjectReference>("connect", Frame, _self, Values(Params));
        if (_disposed)
        {
            await ReleaseAsync();
            return;
        }
        IsMac = await _module.InvokeAsync<bool>("isApplePlatform");
        await SyncAsync();
        if (_disposed)
        {
            return;
        }
        OnReady();
        StateHasChanged();
    }

    /// <summary>Runs once the page responds.</summary>
    protected virtual void OnReady()
    {
    }

    /// <summary>Makes the params the page's, as one step of undo history, unless they're what it has.</summary>
    protected void Commit(TParams next)
    {
        if (next.Equals(Params))
        {
            return;
        }
        _history.RemoveRange(_index + 1, _history.Count - _index - 1);
        _history.Add(next);
        _index = _history.Count - 1;
        Show(next);
    }

    // The params on the page, in the frame and in the URL. Another page for the frame loads in it.
    private void Show(TParams next)
    {
        if (FramePath(next) != FramePath(Params))
        {
            FrameUrl = PreviewUrl(next);
        }
        Params = next;
        _ = SyncAsync();
    }

    private async Task SyncAsync()
    {
        if (_handle is not { } handle)
        {
            return;
        }
        var fonts = Fonts(Params).Select(f => f.Stylesheet).Distinct();
        await handle.InvokeVoidAsync("commit", Values(Params), Path + Query(Params));
        if (!_disposed)
        {
            await handle.InvokeVoidAsync("loadFonts", fonts);
        }
    }

    protected Task ClearPreviewAsync() => _handle?.InvokeVoidAsync("clear").AsTask() ?? Task.CompletedTask;

    protected bool IsLocked(string param) => _locks.Contains(param);

    protected void ToggleLock(string param)
    {
        if (!_locks.Remove(param))
        {
            _locks.Add(param);
        }
    }

    [JSInvokable]
    public void Undo()
    {
        if (!CanUndo)
        {
            return;
        }
        _index--;
        Show(_history[_index]);
        StateHasChanged();
    }

    [JSInvokable]
    public void Redo()
    {
        if (!CanRedo)
        {
            return;
        }
        _index++;
        Show(_history[_index]);
        StateHasChanged();
    }

    protected Task ToggleThemeAsync() => Site.ToggleThemeAsync(Assets["site.js"]);

    public virtual async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        _disposed = true;
        Navigation.LocationChanged -= OnLocationChanged;
        await ReleaseAsync();
    }

    private async Task ReleaseAsync()
    {
        var (handle, module) = (_handle, _module);
        (_handle, _module) = (null, null);
        try
        {
            if (handle is not null)
            {
                await handle.InvokeVoidAsync("dispose");
                await handle.DisposeAsync();
            }
            if (module is not null)
            {
                await module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The page is gone, and its listeners with it.
        }
        _self?.Dispose();
    }
}
