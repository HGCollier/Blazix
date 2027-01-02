using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Blazix.Docs.Components.Docs;

namespace Blazix.Docs.Markdown;

/// <summary>A docs page as Markdown, with what llms.txt lists it by.</summary>
internal sealed record MarkdownPage(string Route, string Title, string Description, string Text);

/// <summary>
/// A docs page as Markdown, which Copy Page copies and View as Markdown opens: the title, the description, and the
/// page's content, where each example is its whole source and the installation tabs are the command shown first.
/// </summary>
internal static partial class DocsMarkdown
{
    /// <summary>The live site, which the pages' links and sources point to wherever the Markdown is served.</summary>
    internal const string Site = "https://blazix-ui.com";

    /// <summary>The page at <paramref name="route"/> as Markdown, or null when it isn't a docs or charts page.</summary>
    public static MarkdownPage? FromPage(IDocument document, string route)
    {
        var url = Site + route;
        if (document.QuerySelector("[data-slot=docs]") is not { } page)
        {
            return FromChartsPage(document, route, url);
        }
        var title = page.QuerySelector("h1")?.TextContent.Trim() ?? "";
        var description = page.QuerySelector("[data-docs-description]")?.TextContent.Trim() ?? "";
        var blocks = new List<string> { $"# {title}" };
        if (description.Length > 0)
        {
            blocks.Add(description);
        }
        blocks.Add($"Source: {url}");
        if (page.QuerySelector("[data-docs-content]") is { } content)
        {
            Blocks(content, blocks);
        }
        var text = string.Join("\n\n", blocks.Where(block => block.Length > 0)) + "\n";
        return new MarkdownPage(route, title, description, text);
    }

    /// <summary>A tab of the charts gallery: each chart's whole source, under its example's name.</summary>
    private static MarkdownPage? FromChartsPage(IDocument document, string route, string url)
    {
        var charts = document.QuerySelectorAll("template[data-example-source]").OfType<IHtmlTemplateElement>().ToList();
        if (charts.Count == 0)
        {
            return null;
        }
        var title = document.QuerySelector("main section h2")?.TextContent.Trim() ?? "Charts";
        var description = document.QuerySelector("main section p")?.TextContent.Trim() ?? "";
        var blocks = new List<string> { $"# {title}" };
        if (description.Length > 0)
        {
            blocks.Add(description);
        }
        blocks.Add($"Source: {url}");
        blocks.Add($"Built with the chart component: see {Site}/docs/components/chart.md for ChartContainer, ChartConfig, the tooltip and the legend.");
        foreach (var chart in charts)
        {
            blocks.Add($"## {chart.GetAttribute("data-example-name")}");
            blocks.Add($"```razor\n{chart.Content.TextContent.Trim()}\n```");
        }
        return new MarkdownPage(route, title, description, string.Join("\n\n", blocks) + "\n");
    }

    /// <summary>llms.txt (https://llmstxt.org): the site in brief, then a link to each page, by section.</summary>
    public static string Index(IEnumerable<MarkdownPage> pages)
    {
        var text = new StringBuilder($"""
            # Blazix

            > shadcn/ui for Blazor: styled components that a CLI copies into your project as Razor source you own, built on
            > the headless Blazix.Primitives package and Tailwind CSS v4, with no Node.js. Each page below is Markdown, with
            > every example's whole source and the API reference.

            Run the CLI with `dnx -y {DocsConfig.Tool} <command>`: `info --json` describes the project, `add <component>` copies
            components in, and `docs <component> --md` prints a page below.

            """);
        foreach (var group in pages.GroupBy(Section).OrderBy(group => group.Key switch { "Guides" => 0, "Components" => 1, "AI Elements" => 2, "Charts" => 3, _ => 4 }))
        {
            text.Append($"\n## {group.Key}\n\n");
            foreach (var page in group)
            {
                var description = page.Description.Length > 0 ? $": {page.Description}" : "";
                text.Append($"- [{page.Title}]({Site}{page.Route}.md){description}\n");
            }
        }
        return text.ToString();
    }

    /// <summary>llms-full.txt: every page, one after another.</summary>
    public static string Full(IEnumerable<MarkdownPage> pages) =>
        string.Join("\n---\n\n", pages.Select(page => page.Text));

    private static string Section(MarkdownPage page)
    {
        if (page.Route.StartsWith("/docs/components/", StringComparison.Ordinal))
        {
            return "Components";
        }
        if (page.Route.StartsWith("/docs/ai-elements", StringComparison.Ordinal))
        {
            return "AI Elements";
        }
        if (page.Route.StartsWith("/charts", StringComparison.Ordinal))
        {
            return "Charts";
        }
        return page.Route.StartsWith("/docs/primitives", StringComparison.Ordinal) ? "Primitives" : "Guides";
    }

    private static void Blocks(IElement container, List<string> output)
    {
        foreach (var element in container.Children)
        {
            if (element.HasAttribute("hidden"))
            {
                continue;
            }
            var tag = element.LocalName;
            switch (tag)
            {
                case ['h', >= '2' and <= '6']:
                    var heading = TrailingHash().Replace(Inline(element), "").Trim();
                    output.Add($"{new string('#', tag[1] - '0')} {heading}");
                    break;
                case "p":
                    output.Add(Inline(element).Trim());
                    break;
                case "ul" or "ol":
                    output.Add(string.Join("\n", element.Children.Select((item, i) =>
                        $"{(tag == "ol" ? $"{i + 1}." : "-")} {Inline(item).Trim()}")));
                    break;
                case "blockquote":
                case var _ when element.GetAttribute("data-slot") == "alert":
                    output.Add(string.Join("\n", Inline(element).Trim().Split('\n').Select(line => $"> {line}")));
                    break;
                case var _ when element.HasAttribute("data-code-figure"):
                    output.Add(Code(element));
                    break;
                case var _ when element.Children.OfType<IHtmlTemplateElement>().FirstOrDefault(t => t.HasAttribute("data-example-source")) is { } source:
                    // A preview: the example's whole source, which the page only shows a few lines of.
                    output.Add($"```razor\n{source.Content.TextContent.Trim()}\n```");
                    break;
                case var _ when element.Children.OfType<IHtmlTableElement>().FirstOrDefault() is { } table:
                    output.Add(Table(table));
                    break;
                case var _ when element.GetAttribute("data-slot") == "tabs":
                    // Installation: the command shown first (the CLI).
                    if (element.QuerySelector("[data-slot=tabs-content]:not([hidden]) code[data-language=bash]") is { } command)
                    {
                        output.Add($"```bash\n{command.TextContent.Trim()}\n```");
                    }
                    break;
                case not ("template" or "script" or "style"):
                    Blocks(element, output);
                    break;
            }
        }
    }

    private static string Inline(INode node)
    {
        var text = new StringBuilder();
        foreach (var child in node.ChildNodes)
        {
            if (child is IText)
            {
                text.Append(Whitespace().Replace(child.TextContent, " "));
                continue;
            }
            if (child is not IElement element || element.GetAttribute("aria-hidden") == "true" || element.ClassList.Contains("sr-only")
                || element.LocalName is "template" or "script" or "style")
            {
                continue;
            }
            var inner = Inline(element);
            switch (element.LocalName)
            {
                case "code": text.Append('`').Append(element.TextContent).Append('`'); break;
                case "strong" or "b": text.Append($"**{inner.Trim()}**"); break;
                case "em" or "i": text.Append($"*{inner.Trim()}*"); break;
                case "a":
                    var href = element.GetAttribute("href") ?? "";
                    text.Append(href.StartsWith('#') ? inner : $"[{inner.Trim()}]({Absolute(href)})");
                    break;
                case "br": text.Append('\n'); break;
                // A block inside inline content (a table cell's description): set it apart.
                case "p" or "div": text.Append(text.ToString().Trim().Length > 0 ? $" — {inner.Trim()}" : inner); break;
                default: text.Append(inner); break;
            }
        }
        return text.ToString();
    }

    private static string Table(IHtmlTableElement table)
    {
        var rows = table.Rows.Select(row => row.Cells.Select(cell => Inline(cell).Trim().Replace("|", "\\|").Replace("\n", "<br>")).ToList()).ToList();
        if (rows.Count == 0)
        {
            return "";
        }
        List<string> lines =
        [
            $"| {string.Join(" | ", rows[0])} |",
            $"| {string.Join(" | ", rows[0].Select(_ => "---"))} |",
            .. rows.Skip(1).Select(row => $"| {string.Join(" | ", row)} |"),
        ];
        return string.Join("\n", lines);
    }

    private static string Code(IElement figure)
    {
        var code = figure.QuerySelector("code");
        var language = code?.GetAttribute("data-language") ?? "";
        var title = figure.QuerySelector("[data-code-title]")?.TextContent.Trim();
        var heading = string.IsNullOrEmpty(title) ? "" : $"{title}:\n\n";
        return $"{heading}```{language}\n{code?.TextContent.TrimEnd()}\n```";
    }

    private static string Absolute(string href) =>
        href.StartsWith('/') ? Site + href : href;

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Whitespace();

    // The anchor link's "#" at the end of a docs heading.
    [GeneratedRegex(@"#\s*$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TrailingHash();
}
