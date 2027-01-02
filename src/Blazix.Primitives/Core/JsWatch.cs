using System.Diagnostics.CodeAnalysis;
using Microsoft.JSInterop;

namespace Blazix.Primitives;

/// <summary>
/// A browser listener from <c>core/util.js</c> (a media query, a keyboard shortcut) that reports to .NET.
/// Starting another one stops the last.
/// </summary>
internal sealed class JsWatch<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] T>(IJSRuntime js, T interop) : IAsyncDisposable where T : class
{
    private DotNetObjectReference<T>? _interop;
    private IJSObjectReference? _watch;
    private int _setup;
    private bool _disposed;

    public async Task StartAsync(string function, params object?[] args)
    {
        var setup = ++_setup;
        await StopAsync();
        var module = await JsModules.EnsureAsync(js, JsModules.Util);
        // Removed, or started again, while the module loaded. The first import can take a while (in Firefox
        // especially), long enough to navigate away: the interop reference may be disposed already.
        if (module is null || _disposed || setup != _setup)
        {
            return;
        }
        _interop ??= DotNetObjectReference.Create(interop);
        try
        {
            var watch = await module.InvokeAsync<IJSObjectReference>(function, [_interop, .. args]);
            if (_disposed || setup != _setup)
            {
                // ...or while the browser started watching: nothing else will stop this watch.
                await StopAsync(watch);
                return;
            }
            _watch = watch;
        }
        catch (Exception e) when (e is JSDisconnectedException or TaskCanceledException or ObjectDisposedException)
        {
            // The circuit went away; nothing to watch.
        }
    }

    // Takes the watch first, so a new start and disposal, both stopping it at once, can't stop it twice.
    private Task StopAsync()
    {
        var watch = _watch;
        _watch = null;
        return StopAsync(watch);
    }

    private static async Task StopAsync(IJSObjectReference? watch)
    {
        if (watch is null)
        {
            return;
        }
        try
        {
            await watch.InvokeVoidAsync("dispose");
            await watch.DisposeAsync();
        }
        catch (Exception e) when (e is JSDisconnectedException or TaskCanceledException or ObjectDisposedException)
        {
            // Already gone with the circuit.
        }
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        await StopAsync();
        _interop?.Dispose();
    }
}
