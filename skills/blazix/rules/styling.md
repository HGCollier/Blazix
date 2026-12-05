# Styling & Tailwind

Tailwind CSS v4, compiled by the project's build (no Node.js). See [customization.md](../customization.md) for theme tokens.
Tailwind finds classes by scanning the project's `.razor` and `.cs` files, so write each class name out in full:
`"text-destructive"`, never `$"text-{color}"`.

## Contents

- Semantic colors
- No raw colors for status
- Built-in variants first
- Class for layout only
- No space-x-* / space-y-*
- `size-*` when equal
- truncate
- No manual dark: color overrides
- Cn() for conditional classes
- No z-index on overlays
- shimmer and scroll-fade

---

## Semantic colors

**Incorrect:**

```razor
<div class="bg-blue-500 text-white">
    <p class="text-gray-600">Secondary text</p>
</div>
```

**Correct:**

```razor
<div class="bg-primary text-primary-foreground">
    <p class="text-muted-foreground">Secondary text</p>
</div>
```

Tokens come in surface/foreground pairs: `background`, `card`, `popover`, `primary`, `secondary`, `muted`, `accent`,
plus `destructive`, `border`, `input`, `ring`, `chart-1`…`chart-5` and the `sidebar-*` set.

---

## No raw colors for status

**Incorrect:**

```razor
<span class="text-emerald-600">+20.1%</span>
<span class="text-red-600">-3.2%</span>
```

**Correct:**

```razor
<Badge Variant="BadgeVariant.Secondary">+20.1%</Badge>
<span class="text-destructive">-3.2%</span>
```

For a success or warning color the theme lacks, ask the user about adding a token (see [customization.md](../customization.md#adding-a-token)).

---

## Built-in variants first

**Incorrect:**

```razor
<Button Class="border border-input bg-transparent hover:bg-accent">Click me</Button>
```

**Correct:**

```razor
<Button Variant="ButtonVariant.Outline">Click me</Button>
```

---

## Class for layout only

`Class` positions and sizes a component (`max-w-md`, `mx-auto`, `mt-4`, `w-full`), not its colors or typography.

**Incorrect:**

```razor
<Card Class="bg-blue-100 text-blue-900 font-bold">
```

**Correct:**

```razor
<Card Class="mx-auto max-w-md">
```

To change how a component looks, in order: a built-in variant, semantic tokens, a theme token in `Styles/theme.css`,
or (for a change the whole app wants) the component's copy in `resolvedPaths.components`, which the user owns.

---

## No space-x-* / space-y-*

`space-y-4` → `flex flex-col gap-4`. `space-x-2` → `flex gap-2`.

```razor
<div class="flex flex-col gap-4">
    <Input />
    <Input />
    <Button>Submit</Button>
</div>
```

---

## `size-*` when equal

`size-10`, not `w-10 h-10`. For avatars, skeletons, icons of your own.

---

## truncate

`truncate`, not `overflow-hidden text-ellipsis whitespace-nowrap`. In a flex row, give the truncating element `min-w-0`.

---

## No manual dark: color overrides

Tokens switch under `.dark`. `bg-background text-foreground`, not `bg-white dark:bg-gray-950`.

---

## Cn() for conditional classes

`Cn()` joins class lists, drops nulls, and resolves Tailwind conflicts so the later class wins (clsx + tailwind-merge).
It lives in the components' namespace: add `@using static <namespace>.ClassNames` (the context's `namespace`).

**Incorrect:**

```razor
<div class="flex items-center @(_active ? "bg-primary text-primary-foreground" : "bg-muted")">
```

**Correct:**

```razor
@using static MyApp.Components.UI.ClassNames

<div class="@Cn("flex items-center", _active ? "bg-primary text-primary-foreground" : "bg-muted")">
```

A component of your own that takes `Class` merges it the same way: `class="@Cn("rounded-lg border p-4", Class)"`.

---

## No z-index on overlays

`Dialog`, `Sheet`, `Drawer`, `AlertDialog`, `DropdownMenu`, `Popover`, `Tooltip`, `HoverCard`, `Select` and `Toaster`
render in the top layer and stack themselves. Never add `z-50` or `z-[999]`.

---

## shimmer and scroll-fade

For a loading-text shimmer ("Thinking…"), the `shimmer` utility. For edges that fade while a container scrolls,
`scroll-fade` (or `scroll-fade-x`, `scroll-fade-b`). Both come with `init` (Styles/Vendor/variants.css).

```razor
<span class="shimmer">Thinking…</span>
<div class="scroll-fade max-h-64 overflow-y-auto">...</div>
```
