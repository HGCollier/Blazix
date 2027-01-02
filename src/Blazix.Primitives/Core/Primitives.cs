using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Blazix.Primitives;

/// <summary>Which way a component lays out its items, and which arrow keys move between them.</summary>
public enum Orientation
{
    Horizontal,
    Vertical,
}

/// <summary>Reading direction, for keyboard navigation and logical placement (<see cref="DirectionProvider"/>).</summary>
public enum TextDirection
{
    Ltr,
    Rtl,
}

/// <summary>Which side of its anchor a popup prefers. It flips if there isn't room.</summary>
public enum Side
{
    Bottom,
    Top,
    Left,
    Right,
    /// <summary>Left in left-to-right layouts, right in right-to-left ones.</summary>
    InlineStart,
    /// <summary>Right in left-to-right layouts, left in right-to-left ones (submenus open here).</summary>
    InlineEnd,
}

/// <summary>How a popup lines up with its anchor along the side it opens on.</summary>
public enum Align
{
    Start,
    Center,
    End,
}

/// <summary>
/// A button's <c>type</c>. <see cref="ButtonTypeExtensions.ToAttributeValue"/> gives the lowercase value the attribute
/// needs (<c>ButtonType.Submit</c> renders <c>type="submit"</c>). A part's own element writes that value. A native
/// element that spreads a part's attributes gets the member name (<c>Submit</c>), because the attributes keep the enum
/// so they can be passed to a Button's <c>Type</c>.
/// </summary>
public enum ButtonType
{
    Button,
    Submit,
    Reset,
}

/// <summary>Maps a <see cref="ButtonType"/> to its <c>type</c> attribute value.</summary>
public static class ButtonTypeExtensions
{
    /// <summary>The attribute value: <c>ButtonType.Submit</c> is <c>submit</c>.</summary>
    public static string ToAttributeValue(this ButtonType type) => type switch
    {
        ButtonType.Button => "button",
        ButtonType.Submit => "submit",
        ButtonType.Reset => "reset",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };
}

/// <summary>Why a popup opened or closed.</summary>
public enum OpenChangeReason
{
    None,
    TriggerPress,
    TriggerHover,
    TriggerFocus,
    OutsidePress,
    EscapeKey,
    ItemPress,
    ClosePress,
    FocusOut,
    ListNavigation,
    CancelOpen,
    SiblingOpen,
    Disabled,
    ImperativeAction,
    Swipe,
}

/// <summary>
/// Passed to a root's <c>OnOpenChange</c> before the change happens. Call <see cref="Cancel"/> to
/// keep the current state.
/// </summary>
public sealed class OpenChangeEventArgs(bool open, OpenChangeReason reason) : EventArgs
{
    public bool Open { get; } = open;

    public OpenChangeReason Reason { get; } = reason;

    public bool Canceled { get; private set; }

    public void Cancel() => Canceled = true;
}

/// <summary>Why a value changed.</summary>
public enum ValueChangeReason
{
    None,
    TriggerPress,
    TriggerHover,
    ItemPress,
    InputChange,
    InputClear,
    InputBlur,
    InputPaste,
    ClearPress,
    ChipRemovePress,
    EscapeKey,
    IncrementPress,
    DecrementPress,
    Keyboard,
    Drag,
    Swipe,

    /// <summary>The popup closed, which puts the value back to where it starts.</summary>
    Close,

    OutsidePress,
    FocusOut,
    ListNavigation,
}

/// <summary>Passed to <c>OnValueChange</c> callbacks before a value changes. <see cref="Cancel"/> keeps the old value.</summary>
public sealed class ValueChangeEventArgs<T>(T value, ValueChangeReason reason) : EventArgs
{
    public T Value { get; } = value;

    /// <summary>What caused it.</summary>
    public ValueChangeReason Reason { get; } = reason;

    public bool Canceled { get; private set; }

    public void Cancel() => Canceled = true;
}

internal static class Ids
{
    private static long _next;

    // Server and WebAssembly components can share a page (Interactive Auto, or islands with their own render
    // modes), and each runtime counts on its own. The browser side finds triggers and popups by id, so the same
    // id from both would anchor one runtime's popup to the other's trigger. WebAssembly ids get their own segment.
    private static readonly string Runtime = OperatingSystem.IsBrowser() ? "w" : "";

    public static string Next(string prefix) => $"blazix-{prefix}-{Runtime}{Interlocked.Increment(ref _next)}";
}

internal static class Js
{
    public const string Root = "./_content/Blazix.Primitives/";

    /// <summary>The style of an input that's in the page for forms and validation but not to be seen.</summary>
    public const string VisuallyHidden =
        "clip-path:inset(50%);overflow:hidden;white-space:nowrap;border:0;padding:0;width:1px;height:1px;margin:-1px;position:absolute;pointer-events:none";

    /// <summary>What JSInterop needs kept on a type it deserializes a result into (its own annotation).</summary>
    public const DynamicallyAccessedMemberTypes Deserialized =
        DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties;

    /// <summary>Whether a call failed because the browser side went away, which leaves nothing to do.</summary>
    public static bool IsGone(Exception e) =>
        e is JSDisconnectedException or TaskCanceledException or ObjectDisposedException;

    public static string Side(Side side) => side switch
    {
        Primitives.Side.Top => "top",
        Primitives.Side.Left => "left",
        Primitives.Side.Right => "right",
        Primitives.Side.InlineStart => "inline-start",
        Primitives.Side.InlineEnd => "inline-end",
        _ => "bottom",
    };

    public static string Align(Align align) => align switch
    {
        Primitives.Align.Center => "center",
        Primitives.Align.End => "end",
        _ => "start",
    };

    public static string Orientation(Orientation orientation) =>
        orientation == Primitives.Orientation.Vertical ? "vertical" : "horizontal";
}

/// <summary>
/// A value a parent may control. Adopts the parent's value only when the parameter changes, so both
/// <c>@bind-Value</c> and "uncontrolled with an initial value" work without extra flags.
/// </summary>
internal sealed class Controlled<T>(T initial, IEqualityComparer<T>? comparer = null)
{
    private readonly IEqualityComparer<T> _comparer = comparer ?? EqualityComparer<T>.Default;
    private bool _seeded;
    private T _lastParameter = initial;

    public T Value { get; set; } = initial;

    /// <summary>Returns true when the parent's new value replaced the current one.</summary>
    public bool Sync(T parameter)
    {
        if (_seeded && _comparer.Equals(_lastParameter, parameter))
        {
            return false;
        }

        _seeded = true;
        _lastParameter = parameter;
        if (_comparer.Equals(Value, parameter))
        {
            return false;
        }

        Value = parameter;
        return true;
    }

    /// <summary>Asks the app, which can cancel, then takes the new value and reports it. False when it was canceled.</summary>
    public async Task<bool> ChangeAsync(T next, ValueChangeReason reason, EventCallback<ValueChangeEventArgs<T>> asking, EventCallback<T?> changed)
    {
        var args = new ValueChangeEventArgs<T>(next, reason);
        await asking.InvokeAsync(args);
        if (args.Canceled)
        {
            return false;
        }
        Value = next;
        await changed.InvokeAsync(next);
        return true;
    }
}

internal static class ValueList
{
    /// <summary>The list with a value added at the end, or taken out. With one value at most, adding replaces the list.</summary>
    public static IReadOnlyList<string> With(IReadOnlyList<string> current, string value, bool on, bool multiple) =>
        (on, multiple) switch
        {
            (false, _) => [.. current.Where(v => v != value)],
            (true, true) => [.. current.Where(v => v != value), value],
            _ => [value],
        };
}

internal sealed class SequenceComparer<T> : IEqualityComparer<IReadOnlyList<T>>
{
    public static readonly SequenceComparer<T> Instance = new();

    public bool Equals(IReadOnlyList<T>? x, IReadOnlyList<T>? y) =>
        ReferenceEquals(x, y) || (x is not null && y is not null && x.SequenceEqual(y));

    public int GetHashCode(IReadOnlyList<T> obj) => obj.Count;
}
