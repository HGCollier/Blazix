# Customization & Theming

Components style themselves with semantic tokens: CSS variables in `Styles/theme.css` (`resolvedPaths.themeCss`),
which Tailwind maps to utilities (`bg-primary`, `text-muted-foreground`, `border-border`, `ring-ring`). Change the look
by editing tokens, not by restyling components. `theme.css` is the user's: `init` never overwrites it.

## Contents

- Tokens
- Adding a token
- Radius
- Contrast
- Dark mode
- Fonts
- Right-to-left
- Changing a component

---

## Tokens

Surface/foreground pairs: the base token colors the surface, `-foreground` the text and icons on it.

| Token | For |
|---|---|
| `background` / `foreground` | The page and default text |
| `card` / `card-foreground` | Cards and panels |
| `popover` / `popover-foreground` | Menus, popovers and other floating surfaces |
| `primary` / `primary-foreground` | High-emphasis actions, selected states |
| `secondary` / `secondary-foreground` | Lower-emphasis filled actions |
| `muted` / `muted-foreground` | Subtle surfaces; descriptions, placeholders, helper text |
| `accent` / `accent-foreground` | Hover, focus and active surfaces |
| `destructive` | Destructive actions, invalid states |
| `border`, `input`, `ring` | Borders, form-control borders, focus rings |
| `chart-1` … `chart-5` | Chart palette |
| `sidebar`, `sidebar-primary`, `sidebar-accent`, `sidebar-border`, `sidebar-ring` (+ `-foreground`) | The Sidebar |
| `radius` | The base corner radius |

Light values are under `:root`, dark values under `.dark`, in OKLCH: `--primary: oklch(0.205 0 0);`.
Any shadcn/ui theme that uses the same token names pastes into `:root` and `.dark`.

---

## Adding a token

Define it under `:root` and `.dark`, then expose it to Tailwind with `@theme inline`, all in `theme.css`:

```css
:root {
  --warning: oklch(0.84 0.16 84);
  --warning-foreground: oklch(0.28 0.07 46);
}

.dark {
  --warning: oklch(0.41 0.11 46);
  --warning-foreground: oklch(0.99 0.02 95);
}

@theme inline {
  --color-warning: var(--warning);
  --color-warning-foreground: var(--warning-foreground);
}
```

Then `bg-warning text-warning-foreground`. Edit `theme.css`; never create another CSS file for tokens.

---

## Radius

`--radius` is `rounded-lg`; `rounded-sm`…`rounded-4xl` scale from it. Change `--radius` to round or square the whole app.

---

## Contrast

The default tokens meet WCAG 2.2 AA in both modes. When changing them, keep:

- `--muted-foreground` and `--destructive`, as text: 4.5:1 against `--background`, `--card`, `--popover` and `--muted`.
- `--input` (control borders, switch and slider tracks): 3:1 against what it sits on.
- `--ring` (a halo at 50% opacity): 3:1 against the background once blended.

---

## Dark mode

Tokens switch under a `.dark` class, on `<html>` for the whole app or on any element for part of it. The setup (a
`<head>` script in `App.razor` so the saved theme applies before paint, a small JS module, and a toggle) is in
`dnx -y Blazix.Cli docs dark-mode`. Write components with tokens and they follow; no `dark:` color classes.

---

## Fonts

`theme.css` asks for Inter and falls back to the system font. Its top comment shows how to load Inter in the `<head>` of `App.razor`.
To use another font, load it there and change `--font-sans` in `theme.css`.

---

## Right-to-left

With `"rtl": true`, `add` copies components with logical classes (`ms-2`, `ps-4`, `start-0`, `text-start`) and flips
directional icons. Write your own markup the same way, and set the direction with a `DirectionProvider` or, across
render modes, `builder.Services.AddCascadingValue(_ => TextDirection.Rtl);` in each Program.cs.
See `dnx -y Blazix.Cli docs rtl`.

---

## Changing a component

The copies in `resolvedPaths.components` are the user's source. For a change the whole app wants (a new variant, a
different default size), edit the copy: a component's variants are an enum and its classes, in its variants file
(`Button/ButtonVariants.cs`). For a one-off, pass `Class` with layout classes, or wrap the component in one of your own.
After editing a copy, `add <component> --overwrite` would discard the edit: use `diff` when updating.
