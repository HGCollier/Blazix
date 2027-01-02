using System.Diagnostics.CodeAnalysis;
using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;

namespace Blazix.Primitives;

/// <summary>
/// A component's handle on its browser-side controller: lazily imports the module (it ships in this
/// package as a static web asset, so there's no &lt;script&gt; tag), creates the controller once,
/// and ignores calls made after the Blazor Server circuit went away.
/// </summary>
internal sealed class JsController(IJSRuntime js, string module, string factory) : IAsyncDisposable
{
    private Task<IJSObjectReference?>? _creation;
    private IJSObjectReference? _module;
    private IJSObjectReference? _controller;
    private bool _disposed;
    private string? _optionsKey;

    public bool IsCreated => _controller is not null;

    /// <summary>Creates the controller the first time; later calls return the same one.</summary>
    public Task<IJSObjectReference?> EnsureAsync(params object?[] args) => _creation ??= CreateAsync(args);

    private async Task<IJSObjectReference?> CreateAsync(object?[] args)
    {
        try
        {
            _module = await js.InvokeAsync<IJSObjectReference>("import", Js.Root + module);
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
    /// when one of them has changed.
    /// </summary>
    public async Task SyncAsync(Dictionary<string, object?> options, params object?[] args)
    {
        var key = string.Join(',', options.Values.Select(value => value is IEnumerable<object> list ? string.Join(';', list) : value?.ToString()));
        if (key == _optionsKey)
        {
            return;
        }
        _optionsKey = key;
        if (_creation is null)
        {
            await EnsureAsync([.. args, options]);
        }
        else
        {
            await InvokeVoidAsync("update", options);
        }
    }

    public Task InvokeVoidAsync(string method, params object?[] args) => InvokeAsync<IJSVoidResult>(method, args);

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
