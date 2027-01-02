using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Blazix.Primitives;

/// <summary>
/// Runs <see cref="OnPressed"/> when a key is pressed with Ctrl (⌘ on macOS) anywhere on the page,
/// e.g. Ctrl+B to toggle a sidebar.
/// Renders nothing.
/// </summary>
public sealed class KeyboardShortcut : ComponentBase, IAsyncDisposable
{
    private JsWatch<KeyboardShortcutInterop>? _watch;
    private string? _watching;

    [Inject] private IJSRuntime JsRuntime { get; set; } = null!;

    /// <summary>The key, as <c>KeyboardEvent.key</c> reports it (case-insensitive), e.g. <c>"b"</c>.</summary>
    [Parameter, EditorRequired] public string Key { get; set; } = "";

    /// <summary>Whether Ctrl or ⌘ must be held. Defaults to true.</summary>
    [Parameter] public bool CtrlOrMeta { get; set; } = true;

    /// <summary>Whether Shift must be held too. Defaults to false.</summary>
    [Parameter] public bool Shift { get; set; }

    /// <summary>Whether Alt (Option on macOS) must be held too. Defaults to false.</summary>
    [Parameter] public bool Alt { get; set; }

    /// <summary>Stop the browser's own handling of the shortcut. Defaults to true.</summary>
    [Parameter] public bool PreventDefault { get; set; } = true;

    /// <summary>Runs when the shortcut is pressed.</summary>
    [Parameter] public EventCallback OnPressed { get; set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var key = $"{Key}|{CtrlOrMeta}|{Shift}|{Alt}|{PreventDefault}";
        if (_watching == key)
        {
            return;
        }
        _watching = key;
        // A dictionary, not an anonymous type: JS interop reflects over the argument, and trimming removes an
        // anonymous type's members.
        var options = new Dictionary<string, object?> { ["ctrlOrMeta"] = CtrlOrMeta, ["shift"] = Shift, ["alt"] = Alt, ["preventDefault"] = PreventDefault };
        _watch ??= new JsWatch<KeyboardShortcutInterop>(JsRuntime, new KeyboardShortcutInterop(this));
        await _watch.StartAsync("watchShortcut", Key, options);
    }

    internal Task PressedAsync() => InvokeAsync(() => OnPressed.InvokeAsync());

    public ValueTask DisposeAsync() => _watch?.DisposeAsync() ?? ValueTask.CompletedTask;
}

internal sealed class KeyboardShortcutInterop(KeyboardShortcut owner)
{
    [JSInvokable]
    public Task Pressed() => owner.PressedAsync();
}
