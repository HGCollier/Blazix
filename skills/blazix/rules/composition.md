# Component Composition

## Contents

- Items and labels inside their Group
- Select needs Items
- Callouts use Alert
- Empty states use Empty
- Toasts use ToastManager and one Toaster
- Choosing between overlay components
- Dialog, Sheet, Drawer and AlertDialog always need a Title
- Card structure
- Button has no loading parameter
- Links that look like buttons
- The sidebar marks the current page with IsActive
- TabsTrigger must be inside TabsList
- Avatar always needs AvatarFallback
- Use existing components instead of custom markup

---

## Items and labels inside their Group

A label names its group, so it must sit inside one; put items in a group too.

**Incorrect:**

```razor
<SelectContent>
    <SelectLabel>Fruits</SelectLabel>
    <SelectItem Value="apple">Apple</SelectItem>
</SelectContent>
```

**Correct:**

```razor
<SelectContent>
    <SelectGroup>
        <SelectLabel>Fruits</SelectLabel>
        <SelectItem Value="apple">Apple</SelectItem>
        <SelectItem Value="banana">Banana</SelectItem>
    </SelectGroup>
</SelectContent>
```

| Item | Group |
|------|-------|
| `SelectItem`, `SelectLabel` | `SelectGroup` |
| `DropdownMenuItem`, `DropdownMenuLabel`, `DropdownMenuSub` | `DropdownMenuGroup` |
| `DropdownMenuRadioItem` | `DropdownMenuRadioGroup` |
| `ContextMenuItem`, `ContextMenuLabel` | `ContextMenuGroup` |
| `MenubarItem`, `MenubarLabel` | `MenubarGroup` |
| `CommandItem` | `CommandGroup` |
| `MessageScrollerItem` | `MessageScrollerContent` |
| `Message` (consecutive, same sender) | `MessageGroup` |
| `Bubble` (stacked) | `BubbleGroup` |
| `Attachment` (in a row) | `AttachmentGroup` |

---

## Select needs Items

`Select` renders its list only when it opens, so pass the options' values and labels as `Items` for the trigger to
show the selected label before then. Loop the same list for the items.

```razor
<Select Items="Plans" @bind-Value="_plan">
    <SelectTrigger id="plan" Class="w-48">
        <SelectValue Placeholder="Choose a plan" />
    </SelectTrigger>
    <SelectContent>
        <SelectGroup>
            @foreach (var plan in Plans)
            {
                <SelectItem Value="@plan.Value">@plan.Label</SelectItem>
            }
        </SelectGroup>
    </SelectContent>
</Select>

@code {
    private string? _plan;
    private static readonly SelectOption[] Plans = [new("free", "Free"), new("pro", "Pro")];
}
```

---

## Callouts use Alert

```razor
<Alert>
    <Icon Data="LucideIcons.Info" />
    <AlertTitle>Heads up</AlertTitle>
    <AlertDescription>Something needs attention.</AlertDescription>
</Alert>
```

`Variant="AlertVariant.Destructive"` for errors.

---

## Empty states use Empty

```razor
<Empty>
    <EmptyHeader>
        <EmptyMedia Variant="EmptyMediaVariant.Icon"><Icon Data="LucideIcons.FolderCode" /></EmptyMedia>
        <EmptyTitle>No projects yet</EmptyTitle>
        <EmptyDescription>Get started by creating your first project.</EmptyDescription>
    </EmptyHeader>
    <EmptyContent>
        <Button>Create Project</Button>
    </EmptyContent>
</Empty>
```

---

## Toasts use ToastManager and one Toaster

Render one `<Toaster />` in the layout (in an interactive part of it, see [blazor.md](./blazor.md#cascading-values-stop-at-a-render-mode)),
register `ToastManager` in every Program.cs, then inject it where toasts start:

```razor
@inject ToastManager Toasts

<Button @onclick="Save">Save</Button>

@code {
    private void Save() =>
        Toasts.Add(new ToastOptions
        {
            Type = "success",            // "success", "info", "warning", "error", "loading", or none
            Title = "Changes saved",
            Description = "Your profile is up to date.",
            ActionLabel = "Undo",
            OnAction = UndoAsync,
        });
}
```

Use `Priority = ToastPriority.High` for errors, so screen readers announce them at once.

---

## Choosing between overlay components

| Use case | Component |
|----------|-----------|
| Focused task that needs input | `Dialog` |
| Confirming a destructive action | `AlertDialog` |
| Side panel with details or filters | `Sheet` |
| Mobile-first bottom panel | `Drawer` |
| Preview on hover | `HoverCard` |
| Small contextual content on click | `Popover` |
| A hint for an icon button | `Tooltip` |

---

## Dialog, Sheet, Drawer and AlertDialog always need a Title

`DialogTitle`, `SheetTitle`, `DrawerTitle`, `AlertDialogTitle` name the popup for assistive technology. Use `Class="sr-only"` if visually hidden.

```razor
<Dialog>
    <DialogTrigger>
        <Render><Button @attributes="context.Attributes" Variant="ButtonVariant.Outline">Edit profile</Button></Render>
    </DialogTrigger>
    <DialogContent Class="sm:max-w-sm">
        <DialogHeader>
            <DialogTitle>Edit profile</DialogTitle>
            <DialogDescription>Make changes to your profile here.</DialogDescription>
        </DialogHeader>
        ...
        <DialogFooter>
            <DialogClose>
                <Render><Button @attributes="context.Attributes" Variant="ButtonVariant.Outline">Cancel</Button></Render>
            </DialogClose>
            <Button Type="ButtonType.Submit">Save changes</Button>
        </DialogFooter>
    </DialogContent>
</Dialog>
```

To open one from code, bind its state: `<Dialog @bind-Open="_open">`.

---

## Card structure

Use the full composition, not everything in `CardContent`:

```razor
<Card>
    <CardHeader>
        <CardTitle>Team Members</CardTitle>
        <CardDescription>Manage your team.</CardDescription>
        <CardAction><Button Variant="ButtonVariant.Outline" Size="ButtonSize.Sm">Invite</Button></CardAction>
    </CardHeader>
    <CardContent>...</CardContent>
    <CardFooter>...</CardFooter>
</Card>
```

`Size="CardSize.Sm"` for compact cards.

---

## Button has no loading parameter

Compose `Spinner` + `data-icon` + `Disabled`:

```razor
<Button Disabled="@_saving">
    @if (_saving)
    {
        <Spinner data-icon="inline-start" />
    }
    Save
</Button>
```

`FocusableWhenDisabled="true"` keeps a disabled button in the tab order while it loads.

---

## Links that look like buttons

Render the `Button` as an `<a>`, or give the `<a>` the button's classes:

```razor
<Button Variant="ButtonVariant.Link" NativeButton="false">
    <Render><a @attributes="context.Attributes" href="/docs">Read the docs</a></Render>
</Button>

<a href="/login" class="@ButtonVariants.Get(ButtonVariant.Secondary, ButtonSize.Sm)">Login</a>
```

---

## The sidebar marks the current page with IsActive

`SidebarMenuButton` styles `data-active` and sets `aria-current="page"` from `IsActive`. `NavLink` only adds an `active`
class, which nothing styles. Render the link through `Render`, compare the URL, and re-render when it changes:

```razor
@implements IDisposable
@inject NavigationManager Navigation

<SidebarMenuItem>
    <SidebarMenuButton IsActive="@IsActive("customers")">
        <Render Context="link">
            <a @attributes="link.Attributes" href="customers"><Icon Data="LucideIcons.Users" /><span>Customers</span></a>
        </Render>
    </SidebarMenuButton>
</SidebarMenuItem>

@code {
    protected override void OnInitialized() => Navigation.LocationChanged += OnLocationChanged;

    // href is relative to the base URL ("" is the home page); customers is active on customers/42 too.
    private bool IsActive(string href)
    {
        var path = Navigation.ToBaseRelativePath(Navigation.Uri);
        var end = path.IndexOfAny(['?', '#']);
        path = (end < 0 ? path : path[..end]).TrimEnd('/');
        return href.Length == 0
            ? path.Length == 0
            : path.Equals(href, StringComparison.OrdinalIgnoreCase) || path.StartsWith(href + "/", StringComparison.OrdinalIgnoreCase);
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e) => InvokeAsync(StateHasChanged);

    public void Dispose() => Navigation.LocationChanged -= OnLocationChanged;
}
```

The full example: `dnx -y Blazix.Cli@1.0.0-rc.1 docs sidebar --md`, under Active Link.

---

## TabsTrigger must be inside TabsList

```razor
<Tabs Value="account">
    <TabsList>
        <TabsTrigger Value="account">Account</TabsTrigger>
        <TabsTrigger Value="password">Password</TabsTrigger>
    </TabsList>
    <TabsContent Value="account">...</TabsContent>
    <TabsContent Value="password">...</TabsContent>
</Tabs>
```

`<TabsList Variant="TabsListVariant.Line">` for underlined tabs.

---

## Avatar always needs AvatarFallback

```razor
<Avatar>
    <AvatarImage Src="@user.ImageUrl" alt="@user.Name" />
    <AvatarFallback>@user.Initials</AvatarFallback>
</Avatar>
```

---

## Use existing components instead of custom markup

| Instead of | Use |
|---|---|
| `<hr>` or `<div class="border-t">` | `<Separator />` |
| `<div class="animate-pulse ...">` | `<Skeleton Class="h-4 w-3/4" />` |
| `<span class="rounded-full bg-green-100 ...">` | `<Badge Variant="BadgeVariant.Secondary">` |
| A styled `div` callout | `Alert` |
| `<kbd>` styled by hand | `<Kbd>⌘K</Kbd>` |
| A list row with media, title and actions | `Item` |
| `<pre><code>` | `CodeBlock` |
