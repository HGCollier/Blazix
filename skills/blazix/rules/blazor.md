# Razor & Blazor

What changes when shadcn/ui's patterns are written as Blazor components.

## Contents

- Class on components, class on HTML elements
- Parameters vs HTML attributes
- Enum parameters
- Custom triggers use Render
- Binding values and open state
- Render modes
- Services
- Cascading values stop at a render mode

---

## Class on components, class on HTML elements

A component that renders an element has a `Class` parameter that it merges into its own classes with `Cn()`, so a later class
wins a conflict. Blazor ignores the case of a parameter's name, so a lowercase `class` on a component does the same. Write
`Class`, as for every parameter, but don't look there for the reason a style is missing.

**Incorrect:**

```razor
<Card class="max-w-md">
<Button class="w-full">Save</Button>
```

**Correct:**

```razor
<Card Class="max-w-md">
<Button Class="w-full">Save</Button>
<div class="flex gap-2">   @* a plain HTML element keeps lowercase class *@
```

---

## Parameters vs HTML attributes

Component parameters are PascalCase C# properties (`Value`, `Disabled`, `Placeholder` on `SelectValue`, `Orientation`).
Anything else is captured and splatted onto the rendered element as an HTML attribute, so HTML attributes stay lowercase:
`id`, `for`, `name`, `placeholder` (on `Input`), `required`, `aria-label`, `aria-invalid`, `data-*`, `@onclick`.

```razor
<FieldLabel for="email">Email</FieldLabel>
<Input id="email" Type="email" placeholder="you@example.com" required @bind-Value="_email" />
<Button Disabled="@_saving" aria-label="Save" @onclick="SaveAsync">Save</Button>
```

A misspelled parameter becomes an HTML attribute instead of an error, so check names against the copy in
`resolvedPaths.components` or the component's docs page. `@` in an attribute value is escaped as `@@` (`Value="@@handle"`).

---

## Enum parameters

Variants, sizes and sides are enums whose members are PascalCase. Pass the member, never a string.

**Incorrect:**

```razor
<Button Variant="outline" Size="sm" Type="submit">
```

**Correct:**

```razor
<Button Variant="ButtonVariant.Outline" Size="ButtonSize.Sm" Type="ButtonType.Submit">
<Badge Variant="BadgeVariant.Secondary">New</Badge>
<SheetContent Side="SheetSide.Left">
<Field Orientation="FieldOrientation.Horizontal">
```

The enum is named after the component: `ButtonVariant`, `ButtonSize` (`Default`, `Xs`, `Sm`, `Lg`, `Icon`, `IconXs`,
`IconSm`, `IconLg`), `BadgeVariant`, `ToggleVariant`, `TabsListVariant`, `EmptyMediaVariant`, `FieldLegendVariant`...
Shared ones (`Side`, `Align`, `Orientation`) come from `Blazix.Primitives`, which `init` adds as a global using.

To style a link like a button, use the variants helper: `<a href="/login" class="@ButtonVariants.Get(ButtonVariant.Secondary, ButtonSize.Sm)">Login</a>`.

---

## Custom triggers use Render

Blazix follows shadcn/ui's Base UI variant: a part that renders its own element takes a `Render` fragment instead of
`asChild`. Spread `context.Attributes` onto your element: they carry the ARIA, data attributes and event handlers that make it work.

**Incorrect:**

```razor
<DialogTrigger>
    <Button Variant="ButtonVariant.Outline">Open</Button>   @* a button inside a button *@
</DialogTrigger>
```

**Correct:**

```razor
<DialogTrigger>
    <Render>
        <Button @attributes="context.Attributes" Variant="ButtonVariant.Outline">Open</Button>
    </Render>
</DialogTrigger>
```

Same for `SheetTrigger`, `DrawerTrigger`, `PopoverTrigger`, `TooltipTrigger`, `DropdownMenuTrigger`, `DialogClose`,
`AlertDialogTrigger` and the rest. Put `@attributes` first so your own parameters win over the spread ones.
Without `Render`, a trigger renders a plain, unstyled `<button>`: use `Render` whenever it should look like a `Button`.
`AlertDialogCancel` and `AlertDialogAction` are buttons already: style them with `Variant` and `Size`, not `Render`.

---

## Binding values and open state

Controls take `Value` + `ValueChanged` (or `Checked`, `Pressed`, `Open`), so `@bind-` works:

```razor
<Input @bind-Value="_name" />
<Switch @bind-Checked="_notifications" />
<Select @bind-Value="_plan" Items="Plans">...</Select>
<ToggleGroup @bind-Value="_views" Multiple="true">...</ToggleGroup>   @* IReadOnlyList<string> *@
<Dialog @bind-Open="_open">...</Dialog>
```

`Value` alone sets the initial value and leaves the component in charge (`<Tabs Value="account">`).
`Input` raises `ValueChanged` on every keystroke; `Textarea` raises it on `change` (add `@oninput` for live updates).
Inside an `EditForm`, see [forms.md](./forms.md#validate-with-editform).

---

## Render modes

The components need interactivity: in static server rendering they render but menus, dialogs and the rest don't respond.
A `Chart` needs it too: prerendered, it's empty until it's interactive, and rendered statically it draws nothing.
Read `interactivity` from the project context:

- `global` set (e.g. `InteractiveServer`): every page is interactive. Nothing to add.
- `global` null in a Web App: give each page that uses the components a render mode,
  `@rendermode InteractiveServer` (or `InteractiveWebAssembly` / `InteractiveAuto`, whichever `server`/`webAssembly` allow).
  The layout stays static, so an interactive piece of it (a header with a menu) becomes its own component:
  `<SiteHeader @rendermode="InteractiveAuto" />`.
- `framework: blazor-webassembly`: everything is interactive.

In a Web App with a `.Client` project (WebAssembly or Auto), pages and components that use Blazix go in the `.Client`
project (`project` in the context), where `add` puts the components: WebAssembly can only load what's in the client.

---

## Services

`add` prints the services a component injects (`ToastManager` for toasts). Register each in **every** Program.cs in
`resolvedPaths.programs`: a `.Client` page also runs on its server host while prerendering and before WebAssembly loads,
and a missing registration fails only once it runs there.

```csharp
builder.Services.AddScoped<ToastManager>();
```

---

## Cascading values stop at a render mode

A `Toaster` or `DirectionProvider` in a static layout doesn't reach an interactive page. Put the `Toaster` in an
interactive part of the layout or give it a mode: `<Toaster @rendermode="InteractiveAuto" />`. For right-to-left, cascade
the direction from each Program.cs: `builder.Services.AddCascadingValue(_ => TextDirection.Rtl);`.
