<p align="center">
  <a href="https://blazix-ui.com" target="_blank" rel="noopener">
    <img width="64" height="64" src="docs/Blazix.Docs/wwwroot/favicon.svg" alt="Blazix" />
  </a>
</p>

<h1 align="center">Blazix</h1>

<div align="center">

Unstyled Blazor primitives and beautifully designed components you copy into your app.
Built with .NET, Tailwind CSS and JavaScript modules for browser behavior, with no Node.js or npm. Open Source. Open Code.

[![license](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Blazix.Primitives](https://img.shields.io/nuget/v/Blazix.Primitives.svg?label=Blazix.Primitives)](https://www.nuget.org/packages/Blazix.Primitives)
[![Blazix.Cli](https://img.shields.io/nuget/v/Blazix.Cli.svg?label=Blazix.Cli)](https://www.nuget.org/packages/Blazix.Cli)
[![NuGet downloads](https://img.shields.io/nuget/dt/Blazix.Primitives.svg)](https://www.nuget.org/packages/Blazix.Primitives)
[![docs](https://github.com/HGCollier/Blazix/actions/workflows/docs.yml/badge.svg)](https://github.com/HGCollier/Blazix/actions/workflows/docs.yml)

</div>

<p align="center">
  <a href="https://blazix-ui.com">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="docs/Blazix.Docs/wwwroot/images/home-dark.png" />
      <img src="docs/Blazix.Docs/wwwroot/images/home-light.png" alt="Blazix components" />
    </picture>
  </a>
</p>

## Installation

**Styled components.** Copy them into your project as source you own:

> [!NOTE]
> 1.0 is a release candidate. To try it, write `Blazix.Cli@1.0.0-rc.1` for `Blazix.Cli` below, and add
> `--version 1.0.0-rc.1` to `dotnet add package`. Without a version, NuGet installs 0.13.0, which doesn't have
> `init --name` or `mcp`.

```bash
dnx Blazix.Cli init                  # in your app's folder, or init --name MyApp for a new app
dnx Blazix.Cli add dropdown-menu
```

**Headless primitives.** Behavior and accessibility, zero styles:

```bash
dotnet add package Blazix.Primitives
```

**Charts.** A port of [Recharts](https://recharts.org) to Blazor, which the `chart` component builds on (`add chart` installs it):

```bash
dotnet add package Blazix.Charts
```

**Scripted chats.** Build, demo and test chat interfaces without a model. See [Scripted Chat](https://blazix-ui.com/docs/helpers/scripted-chat):

```bash
dotnet add package Blazix.Helpers
```

**Icons.** The components draw their icons with the `Icon` component. `dnx Blazix.Cli add` installs the package of the icon set
in `blazix.json`'s `iconLibrary`: [Lucide](https://lucide.dev) by default, or Tabler, Hugeicons, Phosphor, Remix Icon or Font Awesome
with `init --icon-library`. For icons of your own, add the set's package too:

```bash
dotnet add package Blazix.Icons.Lucide
```

No Node.js, npm or `package.json` required. Tailwind runs through its standalone CLI as part of `dotnet build`.

**Agent skill.** Teach AI coding agents (Claude Code, Codex, Cursor...) your project's setup and the components' patterns.
See [Skills](https://blazix-ui.com/docs/skills):

```bash
npx skills add HGCollier/Blazix
```

That's the one step that uses Node.js. Without it, copy [`skills/blazix`](skills/blazix) into your agent's skills folder.

**MCP server.** Let your AI tool search the components and add them for you (Claude Code, Cursor, VS Code, Codex, OpenCode).
See [MCP Server](https://blazix-ui.com/docs/mcp):

```bash
dnx Blazix.Cli mcp init
```

## Accessibility

Blazix's behavior (keyboard use, focus and ARIA) aims for WCAG 2.2 AA and follows the [WAI-ARIA Authoring Practices](https://www.w3.org/WAI/ARIA/apg/) patterns, but it hasn't been tested with screen readers or voice control, and it hasn't been audited.

Checked so far: keyboard use, focus management, ARIA state and [axe](https://github.com/dequelabs/axe-core) scans, in Chromium and Firefox. Automated checks like axe find only some issues.

If your project needs to be accessible, use Blazix at your own risk and test it yourself with the assistive technology your users have. If you find a problem, please [open an issue](https://github.com/HGCollier/Blazix/issues).

## Documentation

Visit [blazix-ui.com/docs](https://blazix-ui.com/docs) to view the documentation for the components, and [blazix-ui.com/docs/primitives](https://blazix-ui.com/docs/primitives) for the primitives.

## Contributing

Please read the [contributing guide](CONTRIBUTING.md).

## License

Licensed under the [MIT license](LICENSE).
