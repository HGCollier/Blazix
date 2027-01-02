---
name: blazix
description: Builds Blazor UI with Blazix components, adding, finding, fixing, debugging, styling and composing them in Razor, including forms, overlays, dashboards and chat interfaces. Provides project context (installed components, icon set, render modes, paths) and component docs. Applies when working in a Blazor project with a blazix.json file, with Blazix or Blazix.Primitives, or when the user asks for "blazix init", "blazix add", or shadcn/ui-style components in Blazor.
user-invocable: false
allowed-tools: Bash(dnx -y Blazix.Cli *), Bash(dnx Blazix.Cli *), Bash(dnx -y Blazix.Cli@*), Bash(dnx Blazix.Cli@*), Bash(dnx.cmd -y Blazix.Cli *), Bash(dnx.cmd Blazix.Cli *), Bash(dnx.cmd -y Blazix.Cli@*), Bash(dnx.cmd Blazix.Cli@*), Bash(dotnet blazix *), PowerShell(dnx -y Blazix.Cli *), PowerShell(dnx Blazix.Cli *), PowerShell(dnx -y Blazix.Cli@*), PowerShell(dnx Blazix.Cli@*), PowerShell(dotnet blazix *)
---

# Blazix

shadcn/ui for Blazor: styled components that the CLI copies into the user's project as Razor source they own, built on the
headless `Blazix.Primitives` package and Tailwind CSS v4 (no Node.js). Component APIs follow shadcn/ui's Base UI variant,
written as Razor: `<Button Variant="ButtonVariant.Outline">`, not `<Button variant="outline">`.

> Run the CLI with `dnx -y Blazix.Cli <command>` (ships with the .NET SDK, from version 10). On Windows, Git Bash finds it only as
> `dnx.cmd -y Blazix.Cli <command>`; PowerShell and cmd find `dnx`. If the repo has a tool manifest
> (`.config/dotnet-tools.json` listing `blazix.cli`), use `dotnet blazix <command>` so the pinned version runs.

> While 1.0 is a release candidate, this skill describes 1.0.0-rc.1, and `Blazix.Cli` alone runs 0.13.0. If the project's
> `version` is a prerelease, or the user wants the release candidate, write `Blazix.Cli@1.0.0-rc.1` for `Blazix.Cli` in every
> command here. Otherwise, a command that 0.13.0 doesn't have prints the CLI's usage: say it needs the release candidate.

## Current Project Context

```
!`dnx -y Blazix.Cli info --json 2>/dev/null || dnx.cmd -y Blazix.Cli info --json 2>/dev/null || echo '{"error": "The Blazix CLI did not run here. Run dnx -y Blazix.Cli info --json yourself (dnx.cmd in Git Bash on Windows), or read blazix.json in the components project."}'`
```

The JSON above is the project's config, installed components, icon set, render modes and file paths. When it has an `error`
(no project in this folder, or several), rerun with `--project <path to the .csproj>`, or do what the error says. If it
isn't JSON at all, the CLI predates `info`: read `blazix.json` in the components project instead.

## Principles

1. **Use existing components first.** Check `dnx -y Blazix.Cli list` before writing custom UI.
2. **Compose, don't reinvent.** Settings page = Tabs + Card + Field controls. Dashboard = Sidebar + Card + Chart + Table.
3. **Use built-in variants before custom styles.** `Variant="ButtonVariant.Outline"`, `Size="ButtonSize.Sm"`.
4. **Use semantic colors.** `bg-primary`, `text-muted-foreground`, never raw values like `bg-blue-500`.

## Critical Rules

These rules are **always enforced**. Each links to a file with Incorrect/Correct pairs.

### Razor & Blazor → [blazor.md](./rules/blazor.md)

- **`Class` on components, `class` on HTML elements.** A component merges `Class` with `Cn()`. Blazor ignores a parameter's case, so `class` works there too, but write `Class`.
- **Parameters are PascalCase, HTML attributes are lowercase.** `Disabled="true"`, `Value="@x"`; `id`, `for`, `placeholder`, `aria-*`, `data-*` pass through.
- **Enum parameters take the enum member.** `Variant="ButtonVariant.Destructive"`, `Type="ButtonType.Submit"`, `Side="Side.Right"`.
- **Custom triggers use `<Render>` and spread `context.Attributes`.** Blazix's `render` prop; there is no `asChild`.
- **Bind with `@bind-Value` / `@bind-Checked` / `@bind-Open`**, or `Value` + `ValueChanged`.
- **Components need an interactive render mode.** Check `interactivity` in the context. In a Web App without a `global` mode, give each page using them `@rendermode`.
- **Services a component injects are registered in every Program.cs in `resolvedPaths.programs`.** `builder.Services.AddScoped<ToastManager>();`

### Styling & Tailwind → [styling.md](./rules/styling.md)

- **`Class` for layout, not styling.** Never override component colors or typography.
- **`flex` with `gap-*` for spacing.** `flex flex-col gap-4`, not `space-y-4`.
- **`size-*` when width and height are equal.** `size-10`, not `w-10 h-10`.
- **`truncate` shorthand**, not `overflow-hidden text-ellipsis whitespace-nowrap`.
- **Semantic tokens handle dark mode.** `bg-background`, not `bg-white dark:bg-gray-950`.
- **`Cn()` for conditional classes**, not interpolated ternaries in a class string.
- **Overlays handle their own stacking.** No `z-*` on Dialog, Sheet, Popover and the rest.

### Forms & Inputs → [forms.md](./rules/forms.md)

- **Forms use `FieldGroup` + `Field`.** Never a raw `div` with `space-y-*` or `grid gap-*` for form layout.
- **`InputGroup` takes `InputGroupInput`/`InputGroupTextarea`**, never a raw `Input`/`Textarea`.
- **Buttons inside inputs use `InputGroupAddon` + `InputGroupButton`.**
- **Option sets (2–7 choices) use `ToggleGroup`.** Don't loop `Button` with manual active state. When one must stay selected, call `args.Cancel()` in `OnValueChange` for an empty value.
- **`FieldSet` + `FieldLegend` group related checkboxes, radios and switches.**
- **Validation: `data-invalid="true"` on `Field`, `aria-invalid="true"` on the control, `FieldError` for the message.** The values are the strings `"true"`/`"false"`.
- **Validate with `EditForm` + `EditContext`** (data annotations or FluentValidation).

### Component Structure → [composition.md](./rules/composition.md)

- **Items always inside their Group.** `SelectItem` → `SelectGroup`. `DropdownMenuItem` → `DropdownMenuGroup`. `CommandItem` → `CommandGroup`.
- **Dialog, Sheet, Drawer and AlertDialog always have a Title.** `Class="sr-only"` if visually hidden.
- **Full Card composition.** `CardHeader`/`CardTitle`/`CardDescription`/`CardContent`/`CardFooter`.
- **Button has no loading parameter.** Compose `Spinner` + `data-icon` + `Disabled`.
- **`TabsTrigger` inside `TabsList`.** **`Avatar` always has `AvatarFallback`.**
- **Charts use Recharts' names, in Razor.** `AreaChart` + `Area`, `Margin="new Margin(0, 12, 0, 12)"` (not `ChartMargin`), `Type="CurveType.Natural"`. Every series takes `Fill`, `Stroke` and `StrokeWidth`, declared on `SeriesBase`. Examples: `docs chart charts/area --md`.
- **The current page's `SidebarMenuButton` gets `IsActive`**, set from `NavigationManager`, with the link in `Render`. `NavLink`'s `active` class doesn't style it.
- **`Select` gets `Items`** so the trigger can show the selected label before the list opens.

### Use Components, Not Custom Markup → [composition.md](./rules/composition.md)

- **Callouts use `Alert`. Empty states use `Empty`. Dividers use `Separator`. Loading placeholders use `Skeleton`. Status labels use `Badge`.**
- **Toasts: inject `ToastManager`, call `Toasts.Add(new ToastOptions { ... })`**, with one `<Toaster />` in an interactive part of the layout.

### Icons → [icons.md](./rules/icons.md)

- **Icons come from the project's set.** `<Icon Data="@(icons.className).Name" />`. Never assume Lucide. `add` puts the `@using` for `Blazix.Icons` and `icons.namespace` in `_Imports.razor`.
- **Icons in `Button` use `data-icon="inline-start"` or `"inline-end"`.**
- **No sizing classes on icons inside components.** Components size their icons.
- **An icon that is a control's only content gets `Label`**, or the control gets `aria-label`.
- **Pass icons as `IconData`, not string keys.**

### Chat & Messaging → [chat.md](./rules/chat.md)

- **Chat UI composes the chat components.** `MessageScroller` for the conversation, `Message` for rows, `Bubble` for surfaces.
- **`MessageScroller` owns scrolling**: following a stream, anchoring, and `MessageScrollerButton` for jump-to-latest.
- **Attachments use `Attachment`; system notes and dividers use `Marker`; assistant activity uses `Trace` + `TraceLine`.**

## Key Patterns

```razor
@* Form layout: FieldGroup + Field, not div + Label. *@
<FieldGroup>
    <Field>
        <FieldLabel for="email">Email</FieldLabel>
        <Input id="email" Type="email" @bind-Value="_email" />
    </Field>
</FieldGroup>

@* Validation: data-invalid on Field, aria-invalid on the control, as strings. *@
<Field data-invalid="true">
    <FieldLabel for="email">Email</FieldLabel>
    <Input id="email" aria-invalid="true" />
    <FieldError Errors="@_emailErrors" />
</Field>

@* Icons in buttons: data-icon, no sizing classes. The class comes from icons.className. *@
<Button>
    <Icon Data="LucideIcons.Search" data-icon="inline-start" />
    Search
</Button>

@* Custom trigger: Render, spreading context.Attributes onto the element. *@
<DialogTrigger>
    <Render>
        <Button @attributes="context.Attributes" Variant="ButtonVariant.Outline">Edit</Button>
    </Render>
</DialogTrigger>

@* Spacing: gap-*, not space-y-*. Class on components, class on elements. *@
<div class="flex flex-col gap-4">       @* correct *@
<Card Class="max-w-md">                  @* correct *@
<Card class="max-w-md">                  @* works, but write Class *@

@* Status colors: Badge variants or semantic tokens, not raw colors. *@
<Badge Variant="BadgeVariant.Secondary">+20.1%</Badge>    @* correct *@
<span class="text-emerald-600">+20.1%</span>             @* wrong *@
```

## Component Selection

| Need                       | Use                                                                                                         |
| -------------------------- | ----------------------------------------------------------------------------------------------------------- |
| Button/action              | `Button` with a `ButtonVariant`; `ButtonGroup` for joined buttons                                           |
| Form inputs                | `Input`, `Textarea`, `Select`, `NativeSelect`, `Combobox`, `Checkbox`, `RadioGroup`, `Switch`, `Slider`, `InputOtp` |
| Toggle between 2–7 options | `ToggleGroup` + `ToggleGroupItem`                                                                           |
| Dates                      | `Calendar`; a date picker is `Popover` + `Calendar` (see `docs date-picker`)                                |
| Data display               | `Table` (data table: `docs data-table`), `Card`, `Badge`, `Avatar`, `Item`, `Kbd`                           |
| Charts                     | `Chart`: `ChartContainer` with Blazix.Charts, a port of Recharts 3 (examples: `docs chart charts/area --md`) |
| Navigation                 | `Sidebar`, `NavigationMenu`, `Breadcrumb`, `Tabs`, `Pagination`, `Menubar`                                  |
| Overlays                   | `Dialog` (modal), `Sheet` (side panel), `Drawer` (bottom sheet), `AlertDialog` (confirmation)               |
| Feedback                   | `Toaster` + `ToastManager`, `Alert`, `Progress`, `Skeleton`, `Spinner`                                      |
| Command palette            | `Command` inside `Dialog`                                                                                   |
| Layout                     | `Card`, `Separator`, `Resizable`, `ScrollArea`, `Accordion`, `Collapsible`, `AspectRatio`, `Carousel`       |
| Empty states               | `Empty`                                                                                                     |
| Menus                      | `DropdownMenu`, `ContextMenu`, `Menubar`                                                                    |
| Tooltips/info              | `Tooltip`, `HoverCard`, `Popover`                                                                           |
| Code                       | `CodeBlock`                                                                                                 |
| Chat / conversation UI     | `MessageScroller`, `Message`, `Bubble`, `Markdown`, `Attachment`, `Marker`, `Trace` (patterns: `docs ai-elements`) |
| Multi-step forms, surveys  | `Questionnaire`                                                                                             |

## Key Fields

The injected project context contains these fields:

- **`namespace`** → the components' namespace. `_Imports.razor` (`resolvedPaths.imports`) has its `@using` once a component is added; use it in `.cs` files.
- **`project` / `host`** → where components live and where Tailwind runs. In a Web App with a `.Client`, components and the pages that use them go in the `.Client` project (`project`); the server project (`host`) serves the CSS.
- **`library`** → when set, several apps share this class library: components and the theme are in it, and a change to them reaches every app. Pages, and components only this app uses, go in the app (`project`).
- **`interactivity`** → `server` / `webAssembly`: the render modes Program.cs enables. `global`: the mode `App.razor` gives every page, or `null` when pages set their own. See [blazor.md](./rules/blazor.md#render-modes).
- **`installed`** → components already added. Only use these; add the rest with the CLI.
- **`iconLibrary`** and **`icons`** → `icons.className` (e.g. `LucideIcons`, `TablerIcons`) is what `Data=` names; `icons.namespace` is its `@using`; `icons.package` is its NuGet package.
- **`style`** → the style the components were copied in. Components of your own should match the added ones' spacing, radius and sizes.
- **`rtl`** → when `true`, write logical classes (`ms-2`, `ps-4`, `start-0`, `text-start`) and add `rtl:rotate-180` to directional icons.
- **`resolvedPaths`** → `components` (where copies live: read them for exact parameters), `themeCss` (design tokens: edit this, never create a new CSS file), `appCss` (the Tailwind entry), `programs` (where services are registered).
- **`framework`** → `blazor-web-app` or `blazor-webassembly` (standalone: no server, everything runs in the browser).

See [cli.md](./cli.md#info) for the full field reference.

## Component Docs, Examples, and Usage

Each component has a page with live examples, their Razor source, and an API reference. `--md` prints pages as Markdown,
with every example's whole source:

```bash
dnx -y Blazix.Cli docs button dialog --md     # the pages themselves
dnx -y Blazix.Cli docs charts/area --md       # the chart gallery: charts/area, /bar, /line, /pie, /radar, /radial, /tooltip
dnx -y Blazix.Cli docs ai-elements/chat --md  # an AI Elements pattern: docs ai-elements lists them
dnx -y Blazix.Cli docs --md                   # llms.txt: every page, with a line on each
dnx -y Blazix.Cli docs                        # the guides' URLs: forms, theming, icons, dark mode, RTL...
```

**When creating, fixing, debugging, or using a component, read its docs page first** with `docs <component> --md`, and
read the copy in `resolvedPaths.components` for its exact parameters. Both are faster and more reliable than guessing from
shadcn/ui's React API. Prefer `--md` to fetching the HTML page: a page fetched as HTML shows only the first lines of each
example. Every page is also at its URL plus `.md` (`https://blazix-ui.com/docs/components/button.md`): fetch that when
the CLI is older and answers `unknown option '--md'`.

## Workflow

1. **Get project context**: injected above. Rerun `dnx -y Blazix.Cli info --json` after `init` or `add`.
2. **Not initialized** (`initialized: false`): run `dnx -y Blazix.Cli init` from the app folder (see [cli.md](./cli.md#init)). Ask before choosing a non-default `--style`, `--icon-library` or `--rtl`.
3. **Check installed components first**: use `installed` from the context. Don't use a component that isn't added; don't re-add one that is.
4. **Find components**: `dnx -y Blazix.Cli list`, and the Component Selection table above.
5. **Get docs and examples**: `dnx -y Blazix.Cli docs <component...> --md`.
6. **Install**: `dnx -y Blazix.Cli add <component...>`. It adds dependencies and packages, and prints any service to register: register it in every Program.cs it names.
7. **Review the added files and your markup**: check missing groups, titles and fallbacks, icons from the right set, the render mode of the page, and the [Critical Rules](#critical-rules).
8. **Build**: `dotnet build` the project. It reports a misspelled component (`RZ10012`) or enum member (`CS0117`), but not a misspelled parameter, which becomes an HTML attribute: check parameter names against the copy in `resolvedPaths.components`.

## Updating Components

The user owns the copies and may have changed them. To pick up a newer version while keeping their changes:

1. `dnx -y Blazix.Cli diff` lists which added components differ from the CLI's version.
2. `dnx -y Blazix.Cli diff <component>` shows the changes: `-` lines are the user's, `+` lines are Blazix's.
3. Decide per file: no local edits → safe to overwrite. Local edits → apply the upstream changes by hand, keeping theirs.
4. **Only run `add <component> --overwrite` with the user's explicit approval.** It replaces their files.

Never fetch component source from GitHub by hand: the CLI rewrites namespaces, icons and RTL classes for this project.

## Quick Reference

```bash
# Create an app, set up (--template server, webassembly, auto or standalone).
dnx -y Blazix.Cli init --name MyApp

# Set up a project (from the app folder, or the solution folder of a Web App with a .Client).
dnx -y Blazix.Cli init
dnx -y Blazix.Cli init --icon-library tabler --rtl --dir Components/UI

# Add components.
dnx -y Blazix.Cli add button card dialog
dnx -y Blazix.Cli add --all

# Inspect.
dnx -y Blazix.Cli info --json
dnx -y Blazix.Cli list
dnx -y Blazix.Cli docs field select --md

# Update.
dnx -y Blazix.Cli diff
dnx -y Blazix.Cli diff dialog
dnx -y Blazix.Cli add dialog --overwrite     # only with approval

# Migrate existing copies.
dnx -y Blazix.Cli migrate icons --to phosphor --yes
dnx -y Blazix.Cli migrate rtl
```

**Icon libraries:** `lucide` (default), `tabler`, `hugeicons`, `phosphor`, `remixicon`, `fontawesome`.

## Detailed References

- [rules/blazor.md](./rules/blazor.md): Class vs class, parameters vs attributes, enums, Render, binding, render modes, services, cascading values
- [rules/forms.md](./rules/forms.md): FieldGroup, Field, InputGroup, ToggleGroup, FieldSet, EditForm validation, invalid and disabled states
- [rules/composition.md](./rules/composition.md): groups, overlays, titles, Card, Tabs, Avatar, Select, Alert, Empty, toasts, Separator, Skeleton, Badge, loading buttons
- [rules/icons.md](./rules/icons.md): the project's icon set, data-icon, sizing, labels, IconData, RTL
- [rules/styling.md](./rules/styling.md): semantic colors, variants, Class, spacing, size, truncate, dark mode, Cn(), z-index, shimmer and scroll-fade
- [rules/chat.md](./rules/chat.md): MessageScroller, Message, Bubble, Attachment, Marker, Trace
- [cli.md](./cli.md): commands, options, the info fields, what init changes
- [customization.md](./customization.md): theme tokens, adding tokens, radius, dark mode, RTL, editing copies
