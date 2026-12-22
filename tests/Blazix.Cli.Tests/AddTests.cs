using System.Net;
using Blazix.Cli.Registries;

namespace Blazix.Cli.Tests;

public sealed class AddTests : CliTest
{
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";

    public AddTests() => WriteApp();

    private static string Item(string name, string body) => $$"""{ "name": "{{name}}", "namespace": "Acme.UI", {{body}} }""";

    private void ServeRepository(string reference, string registry, params (string Path, string Content)[] files)
    {
        Web.Serve($"https://api.github.com/repos/acme/ui/commits/{reference}", Sha);
        Web.Serve($"https://raw.githubusercontent.com/acme/ui/{Sha}/registry.json", registry);
        foreach (var (path, content) in files)
        {
            Web.Serve($"https://raw.githubusercontent.com/acme/ui/{Sha}/{path}", content);
        }
    }

    [Fact]
    public void Adds_a_builtin_item_as_before()
    {
        Assert.Equal(0, Add("badge"));
        Assert.Contains("@namespace Shop.Components.UI", Read("Components/UI/Badge/Badge.razor"));
        Assert.Equal(["label", "utils", "badge"], ReadJson("blazix.json")["installed"]!.AsObject().Select(e => e.Key));
        Assert.Empty(Web.Requests);
    }

    [Fact]
    public void Adds_from_a_file_in_the_apps_namespace()
    {
        Write("r/date-field.json", Item("date-field", """
            "type": "registry:ui", "registryDependencies": ["badge"], "services": ["DateFieldState"],
            "files": [
              { "path": "x/DateField.razor", "type": "registry:ui", "content": "@namespace Acme.UI\n@using Acme.UI.Inner\n<Badge />\n" },
              { "path": "x/DateFieldState.cs", "type": "registry:lib", "content": "namespace Acme.UI;\n// Not Acme.UIKit\npublic sealed class DateFieldState;\n" },
              { "path": "x/DateForm.razor", "type": "registry:component", "content": "<DateField />\n" },
              { "path": "x/Dates.razor", "type": "registry:page", "content": "@page \"/dates\"\n<DateForm />\n" }
            ]
            """));
        Assert.Equal(0, Add("./r/date-field.json"));

        Assert.Equal("@namespace Shop.Components.UI\n@using Shop.Components.UI.Inner\n<Badge />\n", Read("Components/UI/DateField/DateField.razor"));
        Assert.Equal("namespace Shop.Components.UI;\n// Not Acme.UIKit\npublic sealed class DateFieldState;\n", Read("Components/Lib/DateFieldState.cs"));
        Assert.Equal("<DateField />\n", Read("Components/DateForm.razor"));
        Assert.True(Exists("Components/Pages/Dates.razor"));
        Assert.True(Exists("Components/UI/Badge/Badge.razor"));
        Assert.Contains("Register DateFieldState", Output);
        Assert.Contains("Give Components/Pages/Dates.razor a render mode", Output);
        Assert.StartsWith("sha256:", (string?)ReadJson("blazix.json")["installed"]!["./r/date-field.json"]);
    }

    [Fact]
    public void Gives_a_component_without_a_namespace_the_apps()
    {
        Write("a.json", Item("a", """ "type": "registry:ui", "files": [{ "path": "A.razor", "type": "registry:ui", "content": "<p />\n" }] """));
        Assert.Equal(0, Add("a.json"));
        Assert.Equal("@namespace Shop.Components.UI\n<p />\n", Read("Components/UI/A/A.razor"));
    }

    [Fact]
    public void Adds_from_github_at_one_commit()
    {
        ServeRepository("v1", """
            { "name": "acme", "homepage": "h", "namespace": "Acme.UI", "include": ["forms/registry.json"], "items": [{ "name": "broken", "type": "nonsense" }] }
            """,
            ("forms/registry.json", """{ "items": [{ "name": "field", "type": "registry:ui", "files": [{ "path": "Field A.razor", "type": "registry:ui" }] }] }"""),
            ("forms/Field%20A.razor", "@namespace Acme.UI\n"));
        Assert.Equal(0, Add("acme/ui/field#v1"));
        Assert.Equal("@namespace Shop.Components.UI\n", Read("Components/UI/Field/Field A.razor"));
        Assert.Equal(Sha, (string?)ReadJson("blazix.json")["installed"]!["acme/ui/field#v1"]);

        // Another version of it takes its place in the list.
        ServeRepository("HEAD", """{ "name": "acme", "homepage": "h", "items": [{ "name": "field", "type": "registry:ui" }] }""");
        Assert.Equal(0, Add("acme/ui/field"));
        Assert.Equal(["label", "acme/ui/field"], ReadJson("blazix.json")["installed"]!.AsObject().Select(e => e.Key));
    }

    [Fact]
    public void Reads_the_branch_when_githubs_api_is_out_of_requests()
    {
        Web.Serve("https://api.github.com/repos/acme/ui/commits/main", "{}", HttpStatusCode.Forbidden);
        Web.Serve("https://raw.githubusercontent.com/acme/ui/main/registry.json", """{ "name": "acme", "homepage": "h", "items": [{ "name": "a", "type": "registry:ui" }] }""");
        Assert.Equal(0, Add("acme/ui/a#main"));
        Assert.Equal("main", (string?)ReadJson("blazix.json")["installed"]!["acme/ui/a#main"]);
    }

    [Fact]
    public void Adds_from_a_url_with_its_dependencies_first()
    {
        Web.Serve("https://acme.com/r/a.json", Item("a", """ "type": "registry:ui", "registryDependencies": ["https://acme.com/r/b.json", "https://acme.com/r/a.json"] """));
        Web.Serve("https://acme.com/r/b.json", Item("b", """ "type": "registry:ui", "docs": "Read \u001b[2Jme." """));
        Assert.Equal(0, Add("https://acme.com/r/a.json"));
        Assert.Contains("Added https://acme.com/r/b.json, https://acme.com/r/a.json.", Output);
        Assert.Contains("https://acme.com/r/b.json says:\nRead [2Jme.", Output);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "there's nothing at https://acme.com/r/a.json")]
    [InlineData(HttpStatusCode.Unauthorized, "needs you to sign in")]
    [InlineData(HttpStatusCode.InternalServerError, "answered 500. It says: down")]
    public void Says_what_the_server_answered(HttpStatusCode status, string expected)
    {
        Web.Serve("https://acme.com/r/a.json", """{ "message": "down" }""", status);
        Assert.Contains(expected, Assert.Throws<RegistryHttpException>(() => Add("https://acme.com/r/a.json?token=secret".Split('?')[0])).Message);
    }

    [Theory]
    [InlineData("""{ "$schema": "https://ui.shadcn.com/schema/registry-item.json", "name": "a", "type": "registry:ui", "files": [{ "path": "a.tsx", "type": "registry:ui", "content": "" }] }""", "is for React")]
    [InlineData("""{ "$schema": "https://ui.shadcn.com/schema/registry-item.json", "name": "a", "type": "registry:item", "dependencies": ["motion"] }""", "is for React")]
    [InlineData("""{ "name": "acme", "items": [] }""", "is a whole registry")]
    [InlineData("""{ "name": "a", "type": "registry:ui", "files": [{ "path": "A.razor", "type": "registry:ui" }] }""", "has no content")]
    [InlineData("""{ "name": "a", "type": "registry:ui", "registryDependencies": ["./b.json"] }""", "only on its author's machine")]
    [InlineData("<html>", "isn't JSON")]
    public void Refuses_what_it_cant_add(string json, string expected)
    {
        Web.Serve("https://acme.com/r/a.json", json);
        Assert.Contains(expected, Assert.Throws<CliException>(() => Add("https://acme.com/r/a.json")).Message);
    }

    [Theory]
    [InlineData("~/../evil.cs")]
    [InlineData("@ui/../../../evil.cs")]
    [InlineData("/evil.cs")]
    [InlineData("C:/evil.cs")]
    [InlineData(".git/hooks/pre-commit")]
    public void Writes_nothing_when_one_file_would_leave_the_project(string target)
    {
        Write("a.json", Item("a", $$"""
            "type": "registry:item", "files": [
              { "path": "ok.txt", "type": "registry:file", "target": "~/ok.txt", "content": "" },
              { "path": "evil", "type": "registry:file", "target": "{{target}}", "content": "" }
            ]
            """));
        var before = Read("blazix.json");
        Assert.Throws<CliException>(() => Add("badge", "a.json"));
        Assert.False(Exists("ok.txt"));
        Assert.False(Exists("Components/UI/Badge/Badge.razor"));
        Assert.Equal(before, Read("blazix.json"));
    }

    [Fact]
    public void Keeps_your_files_unless_told()
    {
        Write("a.json", Item("label", """ "type": "registry:ui", "files": [{ "path": "Label.razor", "type": "registry:ui", "content": "@namespace Acme.UI\ntheirs\n" }] """));
        Assert.Equal(0, Add("a.json"));
        Assert.Contains("my own label", Read("Components/UI/Label/Label.razor"));
        Assert.Equal(0, Add("a.json", "--overwrite"));
        Assert.Contains("theirs", Read("Components/UI/Label/Label.razor"));
    }

    [Fact]
    public void Puts_css_in_registry_css()
    {
        Write("a.json", Item("a", """
            "type": "registry:ui",
            "cssVars": { "theme": { "ease-odd": "linear" }, "light": { "brand": "oklch(0.7 0.1 200)", "primary": "red", "old": "20 14% 4%" }, "dark": { "brand": "#fff" } },
            "css": {
              "@import \"./extra.css\"": {},
              "@plugin @tailwindcss/typography": {},
              "@layer acme": {},
              "@utility odd": { "color": "red", "@apply flex": {}, "&:hover": { "color": "blue" } },
              "@keyframes wiggle": { "0%, 100%": { "rotate": "3deg" }, "50%": { "rotate": "-3deg" } }
            }
            """));
        Assert.Equal(0, Add("a.json"));
        Assert.Equal("""
            /* CSS of the items you've added from other registries, a section for each. It's yours to edit: add --overwrite rewrites an item's section. */

            /* blazix: a.json */
            @theme inline {
              --ease-odd: linear;
              --color-brand: var(--brand);
              --color-old: var(--old);
              @keyframes wiggle {
                0%, 100% {
                  rotate: 3deg;
                }
                50% {
                  rotate: -3deg;
                }
              }
            }

            :root {
              --brand: oklch(0.7 0.1 200);
              --old: hsl(20 14% 4%);
            }

            .dark {
              --brand: #fff;
            }

            @utility odd {
              color: red;
              @apply flex;
              &:hover {
                color: blue;
              }
            }
            /* blazix: end */

            """.ReplaceLineEndings("\n"), Read("Styles/registry.css"));
        Assert.Equal("""
            @layer acme;
            /* Compiled by Tailwind.targets. */
            @import "tailwindcss" source("..");
            @import "./theme.css";
            @import "./registry.css";
            @import "./extra.css";
            @plugin "@tailwindcss/typography";
            @source not "../bin";

            """.ReplaceLineEndings("\n"), Read("Styles/app.css"));

        var (sheet, app, theme) = (Read("Styles/registry.css"), Read("Styles/app.css"), Read("Styles/theme.css"));
        Assert.Equal(0, Add("a.json"));
        Assert.Equal(0, Add("a.json", "--overwrite"));
        Assert.Equal((sheet, app, theme), (Read("Styles/registry.css"), Read("Styles/app.css"), Read("Styles/theme.css")));
    }

    [Fact]
    public void Puts_a_themes_values_in_theme_css()
    {
        Write("t.json", """{ "name": "t", "type": "registry:theme", "cssVars": { "light": { "primary": "oklch(0.1 0.2 3)", "brand": "red" }, "dark": { "primary": "oklch(0.4 0.5 6)" } } }""");
        Assert.Equal(0, Add("t.json"));
        var theme = Read("Styles/theme.css");
        Assert.True(theme.IndexOf("--primary: oklch(0.1 0.2 3);", StringComparison.Ordinal) < theme.IndexOf(".dark {", StringComparison.Ordinal));
        Assert.True(theme.IndexOf("--primary: oklch(0.4 0.5 6);", StringComparison.Ordinal) > theme.IndexOf(".dark {", StringComparison.Ordinal));
        Assert.Contains("--brand: red;", Read("Styles/registry.css"));
        Assert.DoesNotContain("--primary", Read("Styles/registry.css"));
    }

    [Fact]
    public void Adds_settings_that_arent_there()
    {
        Write("appsettings.Development.json", """{ "smtp": { "Host": "mine" } }""");
        Write("a.json", Item("a", """ "type": "registry:ui", "envVars": { "Smtp:Host": "theirs", "Smtp__Port": "25" } """));
        Assert.Equal(0, Add("a.json"));
        var smtp = ReadJson("appsettings.Development.json")["smtp"]!;
        Assert.Equal(("mine", "25"), ((string?)smtp["Host"], (string?)smtp["Port"]));
    }

    [Fact]
    public void Leaves_settings_with_comments_alone()
    {
        const string settings = "{\n  // mine\n}\n";
        Write("appsettings.Development.json", settings);
        Write("a.json", Item("a", """ "type": "registry:ui", "envVars": { "Key": "value" } """));
        Assert.Equal(0, Add("a.json"));
        Assert.Equal(settings, Read("appsettings.Development.json"));
        Assert.Contains("yourself (it has comments", Output);
    }

    [Fact]
    public void Adds_plain_files_without_a_project()
    {
        Write("rules.json", """{ "name": "rules", "type": "registry:item", "files": [{ "path": "AGENTS.md", "type": "registry:file", "target": "~/AGENTS.md", "content": "Be kind.\n" }] }""");
        Directory.CreateDirectory(Path.Combine(Root, "empty"));
        Directory.SetCurrentDirectory(Path.Combine(Root, "empty"));
        Assert.Equal(0, Add("../rules.json"));
        Assert.Equal("Be kind.\n", Read("empty/AGENTS.md"));
        Directory.SetCurrentDirectory(Root);
    }

    [Fact]
    public void Diffs_an_item_and_lists_it()
    {
        Write("a.json", Item("a", """ "type": "registry:ui", "files": [{ "path": "A.razor", "type": "registry:ui", "content": "@namespace Acme.UI\nnew\n" }] """));
        Assert.Equal(0, Add("a.json"));
        Assert.Equal(0, Commands.Diff(Options.Parse(["a.json"]), "0.13.0"));
        Assert.Contains("Your copy of a.json matches", Output);
        Write("Components/UI/A/A.razor", "@namespace Shop.Components.UI\nold\n");
        Assert.Equal(0, Commands.Diff(Options.Parse(["a.json"]), "0.13.0"));
        Assert.Contains("-old\n+new", Output);
        Assert.Equal(0, Commands.Diff(Options.Parse([]), "0.13.0"));
        Assert.Contains("a.json: from another registry", Output);
    }
}
