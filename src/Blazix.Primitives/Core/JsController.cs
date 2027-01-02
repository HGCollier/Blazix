using System.Collections;
using System.Diagnostics.CodeAnalysis;
using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;

namespace Blazix.Primitives;

/// <summary>
/// A component's handle on its browser-side controller: lazily imports the module (it ships in this
/// package as a static web asset, so there's no &lt;script&gt; tag), creates the controller once,
/// and ignores calls made after the Blazor Server circuit went away. Dispose it with the component.
/// </summary>
/// <param name="js">The component's JS runtime.</param>
/// <param name="module">A script of this package, such as <c>calendar.js</c>.</param>
/// <param name="factory">The function the script exports that returns the controller, an object with a <c>dispose</c> function.</param>
public sealed class JsController(IJSRuntime js, string module, string factory) : IAsyncDisposable
{
    private Task<IJSObjectReference?>? _creation;
    private IJSObjectReference? _module;
    private IJSObjectReference? _controller;
    private bool _disposed;
    private string? _optionsKey;
    private object?[]? _start;

    internal bool IsCreated => _controller is not null;

    /// <summary>
    /// Creates the controller the first time; later calls return the same one. Null when the component was removed
    /// while its script loaded.
    /// </summary>
    public Task<IJSObjectReference?> EnsureAsync(params object?[] args) => _creation ??= _disposed ? Task.FromResult<IJSObjectReference?>(null) : CreateAsync(args);

    private async Task<IJSObjectReference?> CreateAsync(object?[] args)
    {
        try
        {
            _module = await js.InvokeAsync<IJSObjectReference>("import", Js.Root + module);
            // Removed while the script loaded: the element to start on is gone.
            if (_disposed)
            {
                await DisposeRefsAsync();
                return null;
            }
            _controller = await _module.InvokeAsync<IJSObjectReference>(factory, args);
            if (_disposed)
            {
                await DisposeRefsAsync();
                return null;
            }
            return _controller;
        }
        catch (Exception e) when (Js.IsGone(e))
        {
            return null;
        }
    }

    /// <summary>
    /// Creates the controller with these arguments and then the options, and after that only passes it the options
    /// when one of them has changed: to its <c>update</c>, or to its start when the script is still loading.
    /// </summary>
    public async Task SyncAsync(Dictionary<string, object?> options, params object?[] args)
    {
        var key = string.Join(',', options.Values.Select(value => value is IEnumerable list and not string ? string.Join(';', list.Cast<object?>()) : value?.ToString()));
        if (key == _optionsKey)
        {
            return;
        }
        _optionsKey = key;
        if (_creation is null)
        {
            _start = [.. args, options];
            await EnsureAsync(_start);
        }
        else if (_module is null && _start is not null)
        {
            _start[^1] = options;
        }
        else
        {
            await InvokeVoidAsync("update", options);
        }
    }

    /// <summary>Calls one of the controller's functions, once it's created. Does nothing before <see cref="EnsureAsync"/> or after <see cref="DisposeAsync"/>.</summary>
    public Task InvokeVoidAsync(string method, params object?[] args) => InvokeAsync<IJSVoidResult>(method, args);

    /// <summary>Calls one of the controller's functions, once it's created, and returns its result: default before <see cref="EnsureAsync"/> or after <see cref="DisposeAsync"/>.</summary>
    public async Task<T?> InvokeAsync<[DynamicallyAccessedMembers(Js.Deserialized)] T>(string method, params object?[] args)
    {
        var controller = _creation is null ? null : await _creation;
        if (controller is null || _disposed)
        {
            return default;
        }

        try
        {
            return await controller.InvokeAsync<T>(method, args);
        }
        catch (Exception e) when (Js.IsGone(e))
        {
            return default;
        }
    }

    private async Task DisposeRefsAsync()
    {
        try
        {
            if (_controller is not null)
            {
                await _controller.InvokeVoidAsync("dispose");
                await _controller.DisposeAsync();
            }
            if (_module is not null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (Exception e) when (Js.IsGone(e) || e is JSException)
        {
            // Already gone.
        }
        _controller = null;
        _module = null;
    }

    /// <summary>Runs the controller's <c>dispose</c>, also when it's still being created.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        if (_creation is not null)
        {
            await _creation;
        }
        await DisposeRefsAsync();
    }
}
