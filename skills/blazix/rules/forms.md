# Forms & Inputs

## Contents

- Forms use FieldGroup + Field
- InputGroup takes InputGroupInput/InputGroupTextarea
- Buttons inside inputs use InputGroupAddon + InputGroupButton
- Option sets (2–7 choices) use ToggleGroup
- FieldSet + FieldLegend for grouping related fields
- Validate with EditForm
- Invalid and disabled states

---

## Forms use FieldGroup + Field

Always `FieldGroup` + `Field`, never a raw `div` with `space-y-*`. `FieldLabel` points at the control with `for`.

```razor
<FieldGroup>
    <Field>
        <FieldLabel for="email">Email</FieldLabel>
        <Input id="email" Type="email" @bind-Value="_email" />
        <FieldDescription>We'll never share it.</FieldDescription>
    </Field>
    <Field>
        <FieldLabel for="password">Password</FieldLabel>
        <Input id="password" Type="password" @bind-Value="_password" />
    </Field>
</FieldGroup>
```

Use `<Field Orientation="FieldOrientation.Horizontal">` for settings rows and checkboxes,
`FieldOrientation.Responsive` for rows that stack on narrow screens, and `<FieldLabel Class="sr-only">` for visually
hidden labels. `FieldContent` groups a label and description beside a control; `FieldSeparator` divides sections.

**Choosing form controls:**

- Simple text → `Input`; multi-line → `Textarea`
- Dropdown with predefined options → `Select`
- Searchable dropdown → `Combobox`
- Native `<select>` → `NativeSelect`
- Boolean → `Switch` (settings, applies at once) or `Checkbox` (forms, applies on submit)
- Single choice from a few options → `RadioGroup`
- Toggle between 2–7 options → `ToggleGroup` + `ToggleGroupItem`
- One-time code → `InputOtp`
- A number in a range → `Slider`
- A date → `Calendar` in a `Popover` (`docs date-picker`)

---

## InputGroup takes InputGroupInput/InputGroupTextarea

**Incorrect:**

```razor
<InputGroup>
    <Input placeholder="Search..." />
</InputGroup>
```

**Correct:**

```razor
<InputGroup>
    <InputGroupInput placeholder="Search..." @bind-Value="_query" />
    <InputGroupAddon><Icon Data="LucideIcons.Search" /></InputGroupAddon>
    <InputGroupAddon Align="InputGroupAddonAlign.InlineEnd">12 results</InputGroupAddon>
</InputGroup>
```

`Align` is `InlineStart` (default), `InlineEnd`, `BlockStart` or `BlockEnd`. `InputGroupText` holds plain text in an addon.

---

## Buttons inside inputs use InputGroupAddon + InputGroupButton

Never position a `Button` over an `Input` by hand.

**Incorrect:**

```razor
<div class="relative">
    <Input placeholder="Search..." Class="pr-10" />
    <Button Class="absolute top-0 right-0" Size="ButtonSize.Icon"><Icon Data="LucideIcons.Search" /></Button>
</div>
```

**Correct:**

```razor
<InputGroup>
    <InputGroupInput placeholder="Search..." />
    <InputGroupAddon Align="InputGroupAddonAlign.InlineEnd">
        <InputGroupButton Size="InputGroupButtonSize.IconXs" aria-label="Search">
            <Icon Data="LucideIcons.Search" />
        </InputGroupButton>
    </InputGroupAddon>
</InputGroup>
```

---

## Option sets (2–7 choices) use ToggleGroup

Don't loop `Button`s with a manual active state.

**Incorrect:**

```razor
<div class="flex gap-2">
    @foreach (var option in new[] { "daily", "weekly", "monthly" })
    {
        <Button Variant="@(_period == option ? ButtonVariant.Default : ButtonVariant.Outline)"
                @onclick="@(() => _period = option)">@option</Button>
    }
</div>
```

**Correct:**

```razor
<ToggleGroup Variant="ToggleVariant.Outline" Spacing="2" @bind-Value="_period">
    <ToggleGroupItem Value="daily">Daily</ToggleGroupItem>
    <ToggleGroupItem Value="weekly">Weekly</ToggleGroupItem>
    <ToggleGroupItem Value="monthly">Monthly</ToggleGroupItem>
</ToggleGroup>

@code {
    private IReadOnlyList<string>? _period = ["daily"];
}
```

`Value` is always a list of the pressed items' values; one at a time unless `Multiple="true"`.
With a label, use `FieldTitle` and point the group at it:

```razor
<Field Orientation="FieldOrientation.Horizontal">
    <FieldTitle id="theme-label">Theme</FieldTitle>
    <ToggleGroup aria-labelledby="theme-label" Variant="ToggleVariant.Outline" Spacing="2">
        <ToggleGroupItem Value="light">Light</ToggleGroupItem>
        <ToggleGroupItem Value="dark">Dark</ToggleGroupItem>
    </ToggleGroup>
</Field>
```

Pressing the pressed item unpresses it, leaving `Value` empty. For a choice that always has a value (a time range, a
view mode), cancel that change: the item stays pressed. Don't ignore the empty value in `ValueChanged` instead.

```razor
<ToggleGroup Variant="ToggleVariant.Outline" @bind-Value="_range" OnValueChange="KeepOne" aria-label="Time range">
    <ToggleGroupItem Value="3m">3 months</ToggleGroupItem>
    <ToggleGroupItem Value="6m">6 months</ToggleGroupItem>
    <ToggleGroupItem Value="12m">12 months</ToggleGroupItem>
</ToggleGroup>

@code {
    private IReadOnlyList<string>? _range = ["3m"];

    private static void KeepOne(ValueChangeEventArgs<IReadOnlyList<string>> args)
    {
        if (args.Value.Count == 0)
        {
            args.Cancel();
        }
    }
}
```

---

## FieldSet + FieldLegend for grouping related fields

For related checkboxes, radios or switches, not a `div` with a heading. A list of checkboxes is a
`FieldGroup` with `data-slot="checkbox-group"`.

```razor
<FieldSet>
    <FieldLegend Variant="FieldLegendVariant.Label">Notifications</FieldLegend>
    <FieldDescription>Select all that apply.</FieldDescription>
    <FieldGroup data-slot="checkbox-group">
        <Field Orientation="FieldOrientation.Horizontal">
            <Checkbox id="email-notify" @bind-Checked="_email" />
            <FieldLabel for="email-notify" Class="font-normal">Email</FieldLabel>
        </Field>
        <Field Orientation="FieldOrientation.Horizontal">
            <Checkbox id="sms-notify" @bind-Checked="_sms" />
            <FieldLabel for="sms-notify" Class="font-normal">SMS</FieldLabel>
        </Field>
    </FieldGroup>
</FieldSet>
```

---

## Validate with EditForm

Validate with Blazor's `EditForm` and an `EditContext`, using data annotations (`DataAnnotationsValidator`) or
FluentValidation. The full pattern, with every control type, resetting and array fields, is in the guides:
`dnx -y Blazix.Cli docs data-annotations` and `docs fluent-validation`. Its shape:

```razor
@using System.Linq.Expressions

<EditForm EditContext="_editContext" OnSubmit="Submit">
    <DataAnnotationsValidator />
    <FieldGroup>
        <Field data-invalid="@Invalid(() => _model.Email)">
            <FieldLabel for="email">Email</FieldLabel>
            <Input id="email" Type="email" Value="@_model.Email"
                   ValueChanged="@(value => Change(() => _model.Email = value ?? ""))"
                   aria-invalid="@Invalid(() => _model.Email)" />
            <FieldError Errors="@Errors(() => _model.Email)" />
        </Field>
    </FieldGroup>
    <Button Type="ButtonType.Submit">Submit</Button>
</EditForm>

@code {
    private readonly SignUp _model = new();
    private EditContext _editContext = null!;
    private bool _submitted;

    protected override void OnInitialized() => _editContext = new EditContext(_model);

    private void Submit()
    {
        _submitted = true;
        // On .NET 11, await _editContext.ValidateAsync(): Validate() is obsolete there.
        if (_editContext.Validate())
        {
            // Use _model.
        }
    }

    // Validate on submit, then on every change, so errors clear as soon as they're fixed.
    private void Change(Action update)
    {
        update();
        if (_submitted)
        {
            _editContext.Validate();
        }
    }

    private IEnumerable<string> Errors(Expression<Func<object>> field) => _editContext.GetValidationMessages(field).Take(1);

    private string Invalid(Expression<Func<object>> field) => Errors(field).Any() ? "true" : "false";
}
```

Use `Button Type="ButtonType.Submit"` for the submit button: `Button` defaults to `ButtonType.Button`, which doesn't submit.
`FieldError` replaces `ValidationMessage`, so the message is styled and tied to the control's `aria-describedby`.

---

## Invalid and disabled states

Both attributes are needed: `data-invalid`/`data-disabled` on `Field` styles the label and description, and
`aria-invalid`/`Disabled` on the control styles the control. The values are the strings `"true"` and `"false"`:
the styles match `data-[invalid=true]`.

```razor
@* Invalid. *@
<Field data-invalid="true">
    <FieldLabel for="email">Email</FieldLabel>
    <Input id="email" aria-invalid="true" />
    <FieldError>Enter a valid email address.</FieldError>
</Field>

@* Disabled. *@
<Field data-disabled="true">
    <FieldLabel for="email">Email</FieldLabel>
    <Input id="email" Disabled="true" />
</Field>
```

The control that carries `aria-invalid`: `Input`, `Textarea`, `SelectTrigger` (not `Select`), `Checkbox`,
`RadioGroupItem`, `Switch`, `NativeSelect`, each `InputOtpSlot`, `ComboboxInput`.
