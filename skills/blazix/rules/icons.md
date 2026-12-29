# Icons

**Use the project's icon set.** Icons render with `<Icon>` from `Blazix.Icons`, drawing from the set in the
context's `iconLibrary`. `icons.className` names the icons (`LucideIcons`, `TablerIcons`, `HugeiconsIcons`, `PhosphorIcons`, `RemixIcons`, `FontAwesomeIcons`) and
`icons.namespace` is its `@using`. The examples here use Lucide: swap in the project's class, and look the icon's name up in
that set: names differ between sets, and a wrong one is a compile error (`CS0117`).

Usings, once, in `_Imports.razor` (`resolvedPaths.imports`). `add` writes them with the first component that has icons;
add them yourself only if they're missing:

```razor
@using Blazix.Icons
@using Blazix.Icons.Lucide
```

`add` installs the set's package (`icons.package`) with the first component that has icons. For an icon before then:
`dotnet add package Blazix.Icons.Lucide`. Never mix sets in one project: to switch, `dnx -y Blazix.Cli@1.0.0-rc.1 migrate icons --to <set>`.

---

## Icons in Button use data-icon

`data-icon="inline-start"` before the text, `data-icon="inline-end"` after it. No margin or sizing classes.

**Incorrect:**

```razor
<Button>
    <Icon Data="LucideIcons.Search" class="mr-2 size-4" />
    Search
</Button>
```

**Correct:**

```razor
<Button>
    <Icon Data="LucideIcons.Search" data-icon="inline-start" />
    Search
</Button>

<Button Variant="ButtonVariant.Outline">
    Next
    <Icon Data="LucideIcons.ArrowRight" data-icon="inline-end" />
</Button>
```

`Spinner` takes `data-icon` the same way.

---

## No sizing classes on icons inside components

Components size and color their icons with CSS. Leave `size-4`, `w-4 h-4` and colors off icons inside `Button`,
`DropdownMenuItem`, `Alert`, `Badge`, `Sidebar*`, `InputGroupAddon` and the rest, unless the user asks for another size.

```razor
<DropdownMenuItem>
    <Icon Data="LucideIcons.Settings" />
    Settings
</DropdownMenuItem>
```

On an icon of your own, outside a component, size it with `class="size-5"`: `Icon` passes `class`, `style` and other
attributes to its `<svg>`. It takes the text color (`currentColor`); `StrokeWidth` thins or thickens an outline icon.

---

## Icon-only controls need a name

Without `Label`, an icon is decoration (`aria-hidden`). When it's the only content of a button or link, name the control:

```razor
<Button Variant="ButtonVariant.Ghost" Size="ButtonSize.Icon" aria-label="Delete">
    <Icon Data="LucideIcons.Trash2" />
</Button>

@* or *@
<Button Variant="ButtonVariant.Ghost" Size="ButtonSize.Icon">
    <Icon Data="LucideIcons.Trash2" Label="Delete" />
</Button>
```

Pair an icon-only button with a `Tooltip` showing the same name.

---

## Pass icons as IconData, not string keys

Each icon is a typed property, so a typo is a compile error and trimming keeps only the icons the app uses.

**Incorrect:**

```razor
<StatusBadge Icon="check" />

@code {
    private static readonly Dictionary<string, IconData> IconMap = new() { ["check"] = LucideIcons.Check };
}
```

**Correct:**

```razor
<StatusBadge Icon="LucideIcons.Check" />

@* StatusBadge.razor *@
<Badge><Icon Data="Icon" data-icon="inline-start" />@ChildContent</Badge>

@code {
    [Parameter, EditorRequired] public IconData Icon { get; set; } = null!;
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
```

---

## Directional icons in RTL

When the context has `rtl: true`, an icon that points along the line (arrows, chevrons) gets `rtl:rotate-180`:
`<Icon Data="LucideIcons.ChevronRight" class="rtl:rotate-180" />`. The components' own icons already do.
