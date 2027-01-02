using JetBrains.Annotations;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Blazix.Primitives;

public sealed record NumberFieldRenderProps(IReadOnlyDictionary<string, object> Attributes, double? Value, string InputValue, bool Scrubbing, bool Disabled, bool ReadOnly)
    : RenderProps(Attributes);

/// <summary>Cascaded from <see cref="NumberFieldRoot"/> to its parts.</summary>
[PublicAPI]
public sealed class NumberFieldContext
{
    internal NumberFieldContext(NumberFieldRoot root) => Root = root;

    internal NumberFieldRoot Root { get; }

    public double? Value => Root.CurrentValue;

    public string InputValue => Root.InputText;

    public bool Scrubbing => Root.Scrubbing;

    public bool Disabled => Root.IsDisabled;

    public bool ReadOnly => Root.ReadOnly;

    internal NumberFieldRenderProps Props(IReadOnlyDictionary<string, object> attributes) =>
        new(attributes, Value, InputValue, Scrubbing, Disabled, ReadOnly);

    internal void AddState(AttributeBuilder attributes) => attributes
        .FieldState(Root.Field, Root.IsDisabled)
        .Flag("data-scrubbing", Scrubbing)
        .Flag("data-readonly", Root.ReadOnly)
        .Flag("data-required", Root.Required);
}

/// <summary>
/// A numeric input element with increment and decrement buttons, and a scrub area.
/// Values are formatted and parsed with .NET formats in <see cref="Culture"/>.
/// </summary>
public class NumberFieldRoot : PrimitivePart<NumberFieldRenderProps>, IAsyncDisposable
{
    private readonly NumberFieldContext _context;
    private readonly Controlled<double?> _value = new(null);
    private readonly InputValue _display = new("");
    private DotNetObjectReference<NumberFieldInterop>? _interop;
    private JsController? _js;
    private string _id = "";
    private string? _text;
    private string _optionsKey = "";

    public NumberFieldRoot() => _context = new NumberFieldContext(this);

    [Inject] private IJSRuntime JsRuntime { get; set; } = null!;

    [CascadingParameter] internal FieldContext? Field { get; set; }

    [CascadingParameter] private FieldsetContext? Fieldset { get; set; }

    /// <summary>The value, or null when empty. Use <c>@bind-Value</c>, or set it once for an uncontrolled field.</summary>
    [Parameter] public double? Value { get; set; }

    [Parameter] public EventCallback<double?> ValueChanged { get; set; }

    /// <summary>Runs before the value changes; call <c>Cancel()</c> to keep it.</summary>
    [Parameter] public EventCallback<ValueChangeEventArgs<double?>> OnValueChange { get; set; }

    /// <summary>Runs when a change is committed: on blur, Enter, a step, or the end of a scrub.</summary>
    [Parameter] public EventCallback<double?> OnValueCommitted { get; set; }

    [Parameter] public double? Min { get; set; }

    [Parameter] public double? Max { get; set; }

    [Parameter] public double Step { get; set; } = 1;

    /// <summary>The step with Alt held. Defaults to 0.1.</summary>
    [Parameter] public double SmallStep { get; set; } = 0.1;

    /// <summary>The step with Shift held, and for Page Up/Down. Defaults to 10.</summary>
    [Parameter] public double LargeStep { get; set; } = 10;

    /// <summary>Round stepped values to a multiple of the step. Defaults to false.</summary>
    [Parameter] public bool SnapOnStep { get; set; }

    /// <summary>Let typed values go past Min and Max (steps still stop at them). Defaults to false.</summary>
    [Parameter] public bool AllowOutOfRange { get; set; }

    /// <summary>Change the value with the mouse wheel while the input is focused. Defaults to false.</summary>
    [Parameter] public bool AllowWheelScrub { get; set; }

    [Parameter] public bool Disabled { get; set; }

    [Parameter] public bool ReadOnly { get; set; }

    [Parameter] public bool Required { get; set; }

    /// <summary>The name submitted with the form. Defaults to the field's name.</summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>A .NET numeric format string, e.g. "N2", "C" or "P0" (which edits 0.5 as 50%). Defaults to the shortest exact form.</summary>
    [Parameter] public string? Format { get; set; }

    /// <summary>The culture to format and parse in. Defaults to the current culture.</summary>
    [Parameter] public CultureInfo? Culture { get; set; }

    internal double? CurrentValue => _value.Value;

    internal string InputText => _text ?? FormatValue(_value.Value);

    internal bool Scrubbing { get; private set; }

    internal bool IsDisabled => Disabled || (Field?.Disabled ?? false) || (Fieldset?.Disabled ?? false);

    internal string InputId { get; set; } = Ids.Next("number-field-input");

    private string HiddenInputId { get; } = Ids.Next("number-field-value");

    private CultureInfo EffectiveCulture => Culture ?? CultureInfo.CurrentCulture;

    /// <summary>A standard format such as "P0", rather than a custom one such as "0.0%".</summary>
    private bool IsStandardFormat => Format is { Length: > 0 } f && char.IsAsciiLetter(f[0]) && f.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0;

    /// <summary>Whether the format multiplies by 100: "P", or a custom one with a % that isn't escaped or quoted.</summary>
    private bool IsPercent => Format is not null && (IsStandardFormat
        ? Format[0] is 'P' or 'p'
        : Regex.Replace(Format, @"\\.|'[^']*'|""[^""]*""", "", RegexOptions.None, TimeSpan.FromSeconds(1)).Contains('%'));

    /// <summary>Whether the format says how many digits to keep: "N2" and "0.0" do, "N" and "C" leave it to the culture.</summary>
    private bool RoundsToFormat => Format is { Length: > 0 } && (!IsStandardFormat || Format.Length > 1);

    internal bool CanIncrement => !IsDisabled && !ReadOnly && (Max is null || (_value.Value ?? double.MinValue) < Max);

    internal bool CanDecrement => !IsDisabled && !ReadOnly && (Min is null || (_value.Value ?? double.MaxValue) > Min);

    internal Task Dispatch(Func<Task> work) => InvokeAsync(work);

    private string FormatValue(double? value) => value is null ? "" : value.Value.ToString(Format ?? "0.###############", EffectiveCulture);

    /// <summary>Parses typed text leniently: group separators, currency and percent signs are fine.</summary>
    private double? Parse(string text)
    {
        var format = EffectiveCulture.NumberFormat;
        var cleaned = text.Trim()
            .Replace(format.PercentSymbol, "", StringComparison.Ordinal)
            .Replace(format.CurrencySymbol, "", StringComparison.Ordinal)
            .Replace('−', '-')
            .Trim();
        if (cleaned.Length == 0)
        {
            return null;
        }
        if (!double.TryParse(cleaned, NumberStyles.Number | NumberStyles.AllowExponent, EffectiveCulture, out var value)
            && !double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return double.NaN;
        }
        return IsPercent ? value / 100 : value;
    }

    private string AllowedChars()
    {
        var format = EffectiveCulture.NumberFormat;
        return "0123456789+-−eE " + format.NumberDecimalSeparator + format.NumberGroupSeparator + format.CurrencySymbol
            + format.PercentSymbol + format.NegativeSign + format.PositiveSign + format.CurrencyDecimalSeparator + format.CurrencyGroupSeparator;
    }

    private double Clamp(double value)
    {
        if (Min is { } min && value < min)
        {
            return min;
        }
        return Max is { } max && value > max ? max : value;
    }

    /// <summary>The value the format shows, when it says how many digits to keep.</summary>
    private double RoundToFormat(double value)
    {
        if (!RoundsToFormat)
        {
            return value;
        }
        var text = FormatValue(value);
        return Parse(text) is { } rounded && FormatValue(rounded) == text ? rounded : value;
    }

    /// <summary>
    /// Moves by a signed step in decimal, so 0.1 + 0.2 is 0.3. With <see cref="SnapOnStep"/> it lands on a multiple
    /// of the step: the next one in the step's direction, or the nearest for the small step.
    /// </summary>
    private double Move(double value, double step, double count, bool nearest)
    {
        if (step == 0)
        {
            return value;
        }
        var largest = Math.Max(Math.Max(Math.Abs(value), Math.Abs(step * count)), Math.Abs(Min ?? 0));
        if (largest < 1e15 && largest / Math.Abs(step) < 1e15 && ToDecimal(step) is var size && size != 0)
        {
            var origin = SnapOnStep ? WithoutNoise(Min ?? 0, size) : 0;
            var target = WithoutNoise(value, size, SnapOnStep && !nearest ? Math.Max(size.Scale, origin.Scale) : null) + size * ToDecimal(count);
            if (SnapOnStep)
            {
                var half = nearest ? 0.5m : 0;
                target = origin + Math.Floor((target - origin) / size + half) * size;
            }
            return double.Parse(target.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }
        var moved = value + step * count;
        if (!SnapOnStep)
        {
            return moved;
        }
        var from = Min ?? 0;
        return from + Math.Floor((moved - from) / step + (nearest ? 0.5 : 1e-10)) * step;
    }

    private static decimal ToDecimal(double value) =>
        decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>Reads 0.7000000000000001 as 0.7: a shorter number that differs by no more than floating-point noise.</summary>
    private static decimal WithoutNoise(double value, decimal step, int? places = null)
    {
        var exact = ToDecimal(value);
        var tolerance = Math.Min(Math.Abs(step), 1) * 1e-10m;
        // Subtracting can lose several digits, so the number is also compared with one on the grid the step lands on.
        var shorter = places is { } digits ? Math.Round(exact, digits, MidpointRounding.AwayFromZero) : (decimal)value;
        if (places is null)
        {
            tolerance = Math.Min(tolerance, Math.Abs(exact) * 2.220446049250313e-16m);
        }
        return Math.Abs(shorter - exact) <= tolerance ? shorter : exact;
    }

    /// <summary>What the input's value attribute renders: changes only for programmatic changes, never from typing.</summary>
    internal string? DisplayText => _display.Rendered;

    protected override void OnParametersSet()
    {
        if (_value.Sync(Value))
        {
            _text = null;
            _display.Show(FormatValue(_value.Value));
        }
        _id = ElementAttributes.IdOr(AdditionalAttributes, () => _id is { Length: > 0 } ? _id : Ids.Next("number-field"));
        if (Field is { IsItem: false })
        {
            Field.RegisterControl(new FieldControlRegistration(InputId, HiddenInputId, () => _value.Value, InputId, IsDisabled));
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await _display.FlushAsync(JsRuntime, InputId);
        var options = new Dictionary<string, object?>
        {
            ["disabled"] = IsDisabled,
            ["readOnly"] = ReadOnly,
            ["allowWheelScrub"] = AllowWheelScrub,
            ["allowedChars"] = AllowedChars(),
            ["scrubDirection"] = ScrubDirection,
            ["pixelSensitivity"] = PixelSensitivity,
            ["hasMin"] = Min is not null,
            ["hasMax"] = Max is not null,
        };
        var key = string.Join(',', options.Values);
        if (_js is null)
        {
            _js = new JsController(JsRuntime, "number-field.js", "createNumberField");
            _interop = DotNetObjectReference.Create(new NumberFieldInterop(this));
            _optionsKey = key;
            await _js.EnsureAsync(_interop, _id, options);
        }
        else if (key != _optionsKey)
        {
            _optionsKey = key;
            await _js.InvokeVoidAsync("update", options);
        }
    }

    internal string ScrubDirection { get; set; } = "horizontal";

    internal int PixelSensitivity { get; set; } = 2;

    private async Task<bool> SetValueAsync(double? value, ValueChangeReason reason, bool commit)
    {
        if (value is { } v)
        {
            value = AllowOutOfRange && reason is ValueChangeReason.InputChange or ValueChangeReason.InputBlur
                ? RoundToFormat(v)
                : Clamp(RoundToFormat(Clamp(v)));
        }
        // Exact comparison on purpose: any difference is a change the parent should hear about.
        var changed = !Nullable.Equals(value, _value.Value);
        if (changed)
        {
            var args = new ValueChangeEventArgs<double?>(value, reason);
            await OnValueChange.InvokeAsync(args);
            if (args.Canceled)
            {
                _text = null;
                _display.Show(FormatValue(_value.Value));
                StateHasChanged();
                return false;
            }
            _value.Value = value;
            await ValueChanged.InvokeAsync(value);
            if (Field is not null)
            {
                await Field.ValueChangedAsync(value);
            }
        }
        if (commit)
        {
            _text = null;
            _display.Show(FormatValue(_value.Value));
            await OnValueCommitted.InvokeAsync(_value.Value);
        }
        StateHasChanged();
        return changed;
    }

    internal Task StepAsync(int direction, string amount, double count)
    {
        if (IsDisabled || ReadOnly)
        {
            return Task.CompletedTask;
        }
        var step = amount switch
        {
            "large" => LargeStep,
            "small" => SmallStep,
            _ => Step,
        };
        // Start from what's being typed if it parses, else the current value, else the minimum or zero.
        var current = _text is not null && Parse(_text) is { } typed && !double.IsNaN(typed) ? typed : _value.Value;
        var start = (direction > 0 ? Min : Max) ?? 0;
        var next = current is { } from ? Move(from, direction * step, count, nearest: amount == "small") : start;
        return SetValueAsync(next, direction > 0 ? ValueChangeReason.IncrementPress : ValueChangeReason.DecrementPress, commit: true);
    }

    internal Task EdgeAsync(string edge)
    {
        var target = edge == "min" ? Min : Max;
        return target is null ? Task.CompletedTask : SetValueAsync(target, ValueChangeReason.Keyboard, commit: true);
    }

    internal async Task InputAsync(string text)
    {
        _text = text;
        var parsed = Parse(text);
        if (parsed is double.NaN)
        {
            StateHasChanged();
            return;
        }
        await SetValueAsync(parsed, ValueChangeReason.InputChange, commit: false);
    }

    internal async Task CommitAsync()
    {
        if (ReadOnly)
        {
            return;
        }
        // Text nobody edited is only how the value is displayed, so the value isn't read back from it.
        var next = _text is null ? _value.Value : Parse(_text);
        if (next is double.NaN)
        {
            _text = null;
            _display.Show(FormatValue(_value.Value));
            StateHasChanged();
        }
        else if (_text is not null || (next is { } value && RoundToFormat(value).CompareTo(value) != 0))
        {
            await SetValueAsync(next, ValueChangeReason.InputBlur, commit: true);
        }
    }

    internal Task SetScrubbingAsync(bool scrubbing)
    {
        Scrubbing = scrubbing;
        StateHasChanged();
        return scrubbing ? Task.CompletedTask : OnValueCommitted.InvokeAsync(_value.Value);
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        Cascade(builder, _context, BuildPart);
        // Carries the value for forms and the field's validation (required, min, max, step).
        builder.OpenElement(20, "input");
        builder.AddAttribute(21, "type", "number");
        builder.AddAttribute(22, "id", HiddenInputId);
        builder.AddAttribute(23, "name", Name ?? Field?.Name);
        builder.AddAttribute(24, "value", _value.Value?.ToString(CultureInfo.InvariantCulture));
        builder.AddAttribute(25, "min", Min?.ToString(CultureInfo.InvariantCulture));
        builder.AddAttribute(26, "max", Max?.ToString(CultureInfo.InvariantCulture));
        builder.AddAttribute(27, "step", "any");
        builder.AddAttribute(28, "required", Required);
        builder.AddAttribute(29, "disabled", IsDisabled);
        builder.AddAttribute(30, "tabindex", "-1");
        builder.AddAttribute(31, "aria-hidden", "true");
        builder.AddAttribute(32, "style", Js.VisuallyHidden);
        builder.CloseElement();
    }

    protected override void BuildAttributes(AttributeBuilder attributes)
    {
        attributes.Set("id", _id).Set("data-blazix-number-field", "");
        _context.AddState(attributes);
    }

    protected override NumberFieldRenderProps CreateRenderProps(IReadOnlyDictionary<string, object> attributes) => _context.Props(attributes);

    public async ValueTask DisposeAsync()
    {
        Dispose(true);
        if (_js is not null)
        {
            await _js.DisposeAsync();
        }
        _interop?.Dispose();
        GC.SuppressFinalize(this);
    }
}

internal sealed class NumberFieldInterop(NumberFieldRoot root)
{
    [JSInvokable]
    public Task Step(int direction, string amount, double count) => root.Dispatch(() => root.StepAsync(direction, amount, count));

    [JSInvokable]
    public Task Edge(string edge) => root.Dispatch(() => root.EdgeAsync(edge));

    [JSInvokable]
    public Task Commit() => root.Dispatch(root.CommitAsync);

    [JSInvokable]
    public Task Scrub(bool scrubbing) => root.Dispatch(() => root.SetScrubbingAsync(scrubbing));
}

/// <summary>Base for the parts inside a number field.</summary>
public abstract class NumberFieldPart : PrimitivePart<NumberFieldRenderProps>
{
    [CascadingParameter] protected NumberFieldContext NumberField { get; set; } = null!;

    protected override void BuildAttributes(AttributeBuilder attributes) => NumberField.AddState(attributes);

    protected override NumberFieldRenderProps CreateRenderProps(IReadOnlyDictionary<string, object> attributes) => NumberField.Props(attributes);
}

/// <summary>Groups the input with the increment and decrement buttons.</summary>
public class NumberFieldGroup : NumberFieldPart
{
    protected override void BuildAttributes(AttributeBuilder attributes)
    {
        base.BuildAttributes(attributes);
        attributes.Set("role", "group");
    }
}

/// <summary>The native input control in the number field.</summary>
public class NumberFieldInput : NumberFieldPart
{
    private EventCallback<ChangeEventArgs> _onInput;
    private EventCallback<FocusEventArgs> _onFocus;
    private EventCallback<FocusEventArgs> _onBlur;

    protected override string Tag => "input";

    protected override bool IsVoid => true;

    protected override void OnInitialized()
    {
        _onInput = EventCallback.Factory.Create<ChangeEventArgs>(this, e => NumberField.Root.InputAsync(e.Value?.ToString() ?? ""));
        _onFocus = EventCallback.Factory.Create<FocusEventArgs>(this, () => NumberField.Root.Field?.FocusAsync() ?? Task.CompletedTask);
        _onBlur = EventCallback.Factory.Create<FocusEventArgs>(this, async () =>
        {
            await NumberField.Root.CommitAsync();
            if (NumberField.Root.Field is not null)
            {
                await NumberField.Root.Field.BlurAsync();
            }
        });
    }

    protected override void OnParametersSet() =>
        NumberField.Root.InputId = ElementAttributes.IdOr(AdditionalAttributes, () => NumberField.Root.Field?.ControlId ?? NumberField.Root.InputId);

    protected override void BuildAttributes(AttributeBuilder attributes)
    {
        var root = NumberField.Root;
        base.BuildAttributes(attributes);
        attributes
            .Set("id", root.InputId)
            .Set("type", "text")
            .Set("inputmode", root.Min is null or < 0 ? "text" : "decimal")
            .Set("autocomplete", "off")
            .Set("autocorrect", "off")
            .Set("spellcheck", "false")
            .Default("aria-roledescription", "Number field")
            .Set("value", root.DisplayText)
            .Set("disabled", root.IsDisabled)
            .Set("readonly", root.ReadOnly)
            .Set("aria-required", root.Required ? "true" : null)
            .Set("data-blazix-number-input", "")
            .Set("oninput", _onInput)
            .Set("onfocus", _onFocus)
            .Set("onblur", _onBlur)
            .FieldAria(root.Field, labelledByLabel: false);
    }
}

/// <summary>A stepper button that increases the value. Hold it to repeat.</summary>
public class NumberFieldIncrement : NumberFieldPart
{
    protected override string Tag => "button";

    protected virtual bool Up => true;

    protected override void BuildAttributes(AttributeBuilder attributes)
    {
        var root = NumberField.Root;
        var enabled = Up ? root.CanIncrement : root.CanDecrement;
        base.BuildAttributes(attributes);
        attributes
            .Set("type", "button")
            .Set("tabindex", "-1")
            .Default("aria-label", Up ? "Increase" : "Decrease")
            .Set("aria-controls", root.InputId)
            .Set("disabled", !enabled)
            .Flag("data-disabled", !enabled)
            .Set("data-blazix-number-step", Up ? "up" : "down")
            .Set("style", "touch-action:manipulation;user-select:none");
    }
}

/// <summary>A stepper button that decreases the value. Hold it to repeat.</summary>
public class NumberFieldDecrement : NumberFieldIncrement
{
    protected override bool Up => false;
}

/// <summary>An interactive area where the user can drag to change the value.</summary>
public class NumberFieldScrubArea : NumberFieldPart
{
    /// <summary>Which way dragging changes the value. Defaults to horizontal.</summary>
    [Parameter] public Orientation Direction { get; set; } = Orientation.Horizontal;

    /// <summary>How many pixels the pointer must move before the value changes. A higher number is less sensitive. Defaults to 2.</summary>
    [Parameter] public int PixelSensitivity { get; set; } = 2;

    protected override string Tag => "span";

    protected override void OnParametersSet()
    {
        NumberField.Root.ScrubDirection = Js.Orientation(Direction);
        NumberField.Root.PixelSensitivity = PixelSensitivity;
    }

    protected override void BuildAttributes(AttributeBuilder attributes)
    {
        base.BuildAttributes(attributes);
        attributes
            .Set("role", "presentation")
            .Set("data-blazix-number-scrub", "")
            .Set("style", $"touch-action:none;user-select:none;cursor:{(Direction == Orientation.Vertical ? "ns-resize" : "ew-resize")}");
    }
}

/// <summary>
/// A custom cursor shown while scrubbing: the real one
/// is hidden by pointer lock. Renders only while scrubbing, positioned at the virtual pointer.
/// </summary>
public class NumberFieldScrubAreaCursor : NumberFieldPart
{
    protected override string Tag => "span";

    protected override bool IsPresent => NumberField.Scrubbing;

    protected override void BuildAttributes(AttributeBuilder attributes)
    {
        base.BuildAttributes(attributes);
        attributes.Set("role", "presentation").Set("data-blazix-number-scrub-cursor", "");
    }
}
