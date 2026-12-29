# Blazix.Cli

Copies Blazix's styled Blazor components into your project as source you own. No Node.js needed.

For a prerelease, name its version in these commands, such as `dnx Blazix.Cli@1.0.0-rc.1`. `dnx` runs the latest stable version otherwise.

```bash
dnx Blazix.Cli init --name MyApp   # a new Blazor app, set up (--template server, webassembly, auto or standalone)
dnx Blazix.Cli init                # once: Tailwind (standalone binary), theme tokens, usings, Blazix.Primitives
dnx Blazix.Cli init acme/ui/acme   # the same, with a design system from someone else's registry
dnx Blazix.Cli preset resolve      # the preset code for the project's look (preset decode <code> lists what a code picks)
dnx Blazix.Cli add dropdown-menu   # copies the component and its dependencies
dnx Blazix.Cli add acme/ui/date-field   # from someone else's registry: a GitHub repository, a URL or a file
dnx Blazix.Cli -- registry add @acme=https://acme.com/r/{name}.json   # name a registry (dnx needs the -- before an @)
dnx Blazix.Cli -- add @acme/date-field   # then add its items by that name
dnx Blazix.Cli search --query login   # find items in Blazix's registry and the ones you've named
dnx Blazix.Cli -- view @acme/date-field   # read an item, with its code, before adding it
dnx Blazix.Cli mcp init            # set up your AI tool to find and add components (Claude Code, Cursor, VS Code, Codex, OpenCode)
dnx Blazix.Cli build               # turns a registry.json into a registry of your own
dnx Blazix.Cli diff dropdown-menu  # what add --overwrite would change in your copy
dnx Blazix.Cli list                # what's available / installed
dnx Blazix.Cli fonts inter lora    # self-host fonts for your own styles (a typeset), or list them
dnx Blazix.Cli info --json         # the project as the CLI sees it, for agents and scripts
dnx Blazix.Cli docs dialog         # the docs page of a component, or with no names, the guides
dnx Blazix.Cli docs dialog --md    # the page itself, as Markdown with each example's whole code
```

`dnx` ships with the .NET SDK, from version 10. Blazix works on .NET 10 and .NET 11. To pin a version per repo instead:

```bash
dotnet new tool-manifest
dotnet tool install Blazix.Cli
dotnet blazix add dropdown-menu
```

Options: `--project <path>` (when a folder has several projects), `--library <path>` (`init`, put the components in a Razor class
library that several apps share: see https://blazix-ui.com/docs/class-library), `--dir <folder>` (`init`, default `Components/UI`),
`--rtl` (`init`, copy components right-to-left ready), `--icon-library <name>` (`init`, the components' icon set),
`--all` (`add`, every component), `--overwrite` (`add`, replace files you already have),
`--dry-run`, `--diff [file]` and `--view [file]` (`add`, show what it would write, and write nothing),
`--path <folder>` (`add`, put the items you name in another folder),
`--skip-package` (don't touch package references).

`init` picks the theme it writes into `Styles/theme.css` as [shadcn/create](https://ui.shadcn.com/create) does:
`--base-color` (the grays: `neutral`, `stone`, `zinc`, `mauve`, `olive`, `mist`, `taupe`), `--theme` (the primary color: the
base color's own, or `blue`, `emerald`, `rose` and 14 more), `--chart-color`, `--radius` (`none`, `small`, `medium`, `large`),
`--font` and `--font-heading` (Geist by default, or any of shadcn's 26 fonts), `--menu-accent bold` and `--pointer`. It
downloads the fonts from npm (their Fontsource packages, checked against their hashes) into `wwwroot/fonts`, so the app
serves them itself. It never overwrites an existing `theme.css`. See https://blazix-ui.com/docs/theming.

```bash
dnx Blazix.Cli init --base-color stone --theme blue --font inter --radius large
```

Registries on the [public list](https://blazix-ui.com/docs/registry/directory) work by their names, with no `registry add`.

Registries can be private: `blazix.json` gives one headers or parameters, with keys from environment variables, and a private
GitHub repository takes the GitHub CLI's sign-in or `GH_TOKEN`. See https://blazix-ui.com/docs/registry/authentication.

`dnx Blazix.Cli diff` previews what `add --overwrite` would change, before you run it. With no items, it says whether each
component you've added still matches this version's copy. With items (and their dependencies), it shows the changes to their
files as a unified diff, where `-` lines are yours and `+` lines are this version's. It keeps no record of what was copied,
so your own edits and upstream changes both show as differences.

For right-to-left apps, `init --rtl` sets `"rtl": true` in `blazix.json`, and `add` then copies components with logical
classes (`ms-2`, `start-0`, `text-start`). `dnx Blazix.Cli migrate rtl [path]` converts components you already copied.

The components draw their icons with the `Icon` component, from the set in `blazix.json`'s `"iconLibrary"`: `lucide` (the default),
`tabler`, `hugeicons`, `phosphor`, `remixicon` or `fontawesome`. `init` and `add` install that set's package (`Blazix.Icons.Lucide`,
...), and `add` writes `<Icon Data="LucideIcons.ChevronDown" />`. Pick one with `init --icon-library tabler`, and switch components
you already copied with `dnx Blazix.Cli migrate icons --to phosphor`. `add` takes no `--icon-library`: it refuses a set other than
the one in `blazix.json`. `migrate icons` asks which libraries to migrate from and to (or takes `--from` and `--to`, which must
differ), and confirms before it writes; `--yes` skips the confirmation. It moves the `<Icon>`s, and lists the icons with no
equivalent in the new library, which it leaves as they are. Copies from earlier versions draw their icons inline, as SVG:
`migrate icons` leaves those alone, and `add --overwrite` replaces a copy with one that uses `<Icon>`s.
`migrate base-color --to stone` changes the grays in `Styles/theme.css` the same way, and leaves the values you edited.
`migrate --list` lists the migrations.
For icons of your own, add the set's package: `dotnet add package Blazix.Icons.Lucide`.

For AI coding agents, the Blazix skill reads `info --json` and teaches the components' patterns:
`npx skills add HGCollier/Blazix`. See https://blazix-ui.com/docs/skills.
