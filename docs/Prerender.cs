// A script, run with `dotnet run`: not native-compiled, which file-based apps are by default.
#:property PublishAot=false
#:package AngleSharp

// Pre-renders the published docs app into a static site for GitHub Pages:
//   dotnet run docs/Prerender.cs -- <publish dir> <output dir> [<sources dir>]
//
// The docs are a Blazor Web App whose server only prerenders pages, so the whole site can be saved as files.
// This starts the published app, saves every page as HTML (/docs/cli -> docs/cli.html, which Pages serves at
// /docs/cli), copies wwwroot, and downloads each asset a page references from the running app: MapStaticAssets
// serves fingerprinted URLs (app.<hash>.css) that aren't files on disk. WebAssembly takes over in the browser
// as it does on the real host.
//
// Pages are found by crawling links from / and from the @page directives under <sources dir> (default: docs/),
// so a page nothing links to is still saved. Any page that doesn't return 200 fails the run.
//
// Each docs page is also saved as Markdown (/docs/components/button -> docs/components/button.md), with every
// example's whole source, and listed in llms.txt; llms-full.txt has them all. Agents read these, and the CLI prints
// them (blazix docs <item> --md): a reader that drops template elements and scripts sees only a few lines of each example.

using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using Blazix.Docs.Prerendering;

if (args.Length < 2)
{
    await Console.Error.WriteLineAsync("usage: dotnet run Prerender.cs -- <publish dir> <output dir> [<sources dir>]");
    return 2;
}

var publishDir = Path.GetFullPath(args[0]);
var outputDir = Path.GetFullPath(args[1]);
var sourcesDir = Path.GetFullPath(args.Length > 2 ? args[2] : AppContext.GetData("EntryPointFileDirectoryPath") as string ?? ".");
const string notFoundRoute = "/not-found";
const int port = 5287;
var origin = new Uri($"http://127.0.0.1:{port}");

if (Directory.Exists(outputDir))
{
    Directory.Delete(outputDir, recursive: true);
}
Directory.CreateDirectory(outputDir);

// 1. Everything published under wwwroot (the WebAssembly runtime, the primitives' JS modules, images...).
var wwwroot = Path.Combine(publishDir, "wwwroot");
foreach (var file in Directory.EnumerateFiles(wwwroot, "*", SearchOption.AllDirectories))
{
    // Pre-compressed copies: GitHub Pages compresses on its own and never serves these.
    if (Path.GetExtension(file) is ".br" or ".gz")
    {
        continue;
    }
    var target = Path.Combine(outputDir, Path.GetRelativePath(wwwroot, file));
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    File.Copy(file, target, overwrite: true);
}

// 2. The app, on a local port.
// The dotnet that runs this script, by absolute path: <dotnet root>/shared/Microsoft.NETCore.App/<version>/ is the runtime.
var dotnet = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..",
    OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
var app = Process.Start(new ProcessStartInfo(dotnet)
{
    ArgumentList = { Path.Combine(publishDir, "Blazix.Docs.dll"), "--urls", origin.ToString() },
    WorkingDirectory = publishDir,
    Environment = { ["ASPNETCORE_ENVIRONMENT"] = "Production" },
    RedirectStandardOutput = true,
    RedirectStandardError = true,
})!;
app.OutputDataReceived += (_, _) => { };
app.ErrorDataReceived += (_, e) => { if (e.Data is { Length: > 0 }) Console.Error.WriteLine($"  app: {e.Data}"); };
app.BeginOutputReadLine();
app.BeginErrorReadLine();

try
{
    // No automatic decompression or Accept-Encoding: assets are saved exactly as served, uncompressed.
    using var http = new HttpClient { BaseAddress = origin, Timeout = TimeSpan.FromSeconds(60) };
    await WaitUntilUp(http, app);

    var seeds = Directory.EnumerateFiles(sourcesDir, "*.razor", SearchOption.AllDirectories)
        .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
        .SelectMany(f => Patterns.PageDirective().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
        .Where(route => !route.Contains('{') && !string.Equals(route, "/Error", StringComparison.OrdinalIgnoreCase))
        .Append("/")
        .ToHashSet(StringComparer.Ordinal);

    var pending = new Queue<string>(seeds.Order(StringComparer.Ordinal));
    var seen = new HashSet<string>(pending, StringComparer.Ordinal);
    var assets = new HashSet<string>(StringComparer.Ordinal);
    var failures = new List<string>();
    var pages = 0;
    var markdownPages = new List<MarkdownPage>();
    var parser = new HtmlParser();

    while (pending.TryDequeue(out var route))
    {
        using var response = await http.GetAsync(route);
        var html = await response.Content.ReadAsStringAsync();
        // Every page must answer 200, except the not-found page, which may also answer 404.
        var ok = response.StatusCode == HttpStatusCode.OK || (route == notFoundRoute && response.StatusCode == HttpStatusCode.NotFound);
        if (!ok)
        {
            failures.Add($"{route}: {(int)response.StatusCode}");
            continue;
        }

        if (route == notFoundRoute)
        {
            // GitHub Pages serves 404.html for any missing path; the router then shows the not-found page.
            Write("404.html", html);
        }
        else if (route == "/")
        {
            Write("index.html", html);
        }
        else
        {
            var path = route.TrimStart('/');
            Write(path + ".html", html);
            // Pages redirects /docs to /docs/ when a docs/ folder exists, so a page with child pages is saved there too.
            Write(path + "/index.html", html);
            if ((route.StartsWith("/docs", StringComparison.Ordinal) || route.StartsWith("/charts", StringComparison.Ordinal))
                && Markdown.FromPage(await parser.ParseDocumentAsync(html), Markdown.Site + route) is { } markdown)
            {
                Write(path + ".md", markdown.Text);
                // /charts is its first tab again (/charts/area), so llms.txt lists that once.
                if (route != "/charts")
                {
                    markdownPages.Add(markdown with { Route = route });
                }
            }
        }
        pages++;

        foreach (var (url, isLink) in LocalUrls(html))
        {
            if (Path.HasExtension(url))
            {
                assets.Add(url);
            }
            else if (isLink && seen.Add(url))
            {
                pending.Enqueue(url);
            }
        }
    }

    // 3. Assets the pages reference that aren't files in wwwroot under that name (fingerprinted URLs).
    var downloaded = 0;
    foreach (var asset in assets.Order(StringComparer.Ordinal))
    {
        var target = Path.Combine(outputDir, Uri.UnescapeDataString(asset.TrimStart('/')));
        if (File.Exists(target))
        {
            continue;
        }
        using var response = await http.GetAsync(asset);
        if (!response.IsSuccessStatusCode)
        {
            failures.Add($"{asset}: {(int)response.StatusCode}");
            continue;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllBytesAsync(target, await response.Content.ReadAsByteArrayAsync());
        downloaded++;
    }

    // 4. The Markdown pages' index for agents (https://llmstxt.org), and all of them in one file.
    var ordered = markdownPages.OrderBy(page => page.Route, StringComparer.Ordinal).ToList();
    Write("llms.txt", Markdown.Index(ordered));
    Write("llms-full.txt", string.Join("\n---\n\n", ordered.Select(page => page.Text)));

    Console.WriteLine($"Saved {pages} pages ({markdownPages.Count} as Markdown too) and {downloaded} fingerprinted assets to {outputDir}");
    if (failures.Count > 0)
    {
        await Console.Error.WriteLineAsync("Failed:\n  " + string.Join("\n  ", failures));
        return 1;
    }
    return 0;
}
finally
{
    if (!app.HasExited)
    {
        app.Kill(entireProcessTree: true);
    }
    app.Dispose();
}

void Write(string relative, string content)
{
    var target = Path.Combine(outputDir, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    File.WriteAllText(target, content);
}

static async Task WaitUntilUp(HttpClient http, Process app)
{
    for (var attempt = 0; attempt < 120; attempt++)
    {
        if (app.HasExited)
        {
            throw new InvalidOperationException($"The docs app exited with code {app.ExitCode} before it started listening.");
        }
        try
        {
            using var response = await http.GetAsync("/");
            return;
        }
        catch (HttpRequestException)
        {
            await Task.Delay(500);
        }
    }
    throw new TimeoutException("The docs app didn't start listening within 60 seconds.");
}

// Same-origin URLs in a page, as root-relative paths without query or fragment (the base href is /).
// isLink: an <a>/<link> href, which may be another page. The import map's entries are assets.
static IEnumerable<(string Url, bool IsLink)> LocalUrls(string html)
{
    var attributes = Patterns.UrlAttribute().Matches(html).Select(m => (m.Groups["url"].Value, m.Groups["attr"].Value == "href"));
    var importMap = Patterns.ImportMap().Match(html) is { Success: true } map
        ? Patterns.JsonString().Matches(map.Groups[1].Value).Select(m => (m.Groups[1].Value, false))
        : [];
    foreach (var (raw, isLink) in attributes.Concat(importMap))
    {
        var end = raw.IndexOfAny(['#', '?']);
        var url = end < 0 ? raw : raw[..end];
        if (url.Length == 0 || url.StartsWith("//", StringComparison.Ordinal) || url.Contains(':'))
        {
            continue; // fragment-only, protocol-relative, or another scheme (https:, mailto:, data:, sha256-...)
        }
#pragma warning disable S1075 // A URL path, not a file path.
        url = "/" + url.TrimStart('.', '/');
#pragma warning restore S1075
        yield return (url.Length > 1 ? url.TrimEnd('/') : url, isLink);
    }
}

namespace Blazix.Docs.Prerendering
{
    using AngleSharp.Dom;
    using AngleSharp.Html.Dom;

    /// <summary>A docs page as Markdown, with what llms.txt lists it by.</summary>
    internal sealed record MarkdownPage(string Route, string Title, string Description, string Text);

    /// <summary>
    /// A docs page as Markdown, by the rules of Copy Page (copyPage in site.js): the title, the description, and the
    /// page's content, where each example is its whole source and the installation tabs are the command shown first.
    /// </summary>
    internal static class Markdown
    {
        public const string Site = "https://blazix-ui.com";

        public static MarkdownPage? FromPage(IDocument document, string url)
        {
            if (document.QuerySelector("[data-slot=docs]") is not { } page)
            {
                return FromChartsPage(document, url);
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
            return new MarkdownPage("", title, description, text);
        }

        /// <summary>A tab of the charts gallery: each chart's whole source, under its example's name.</summary>
        private static MarkdownPage? FromChartsPage(IDocument document, string url)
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
            return new MarkdownPage("", title, description, string.Join("\n\n", blocks) + "\n");
        }

        public static string Index(IEnumerable<MarkdownPage> pages)
        {
            var text = new StringBuilder("""
                # Blazix

                > shadcn/ui for Blazor: styled components that a CLI copies into your project as Razor source you own, built on
                > the headless Blazix.Primitives package and Tailwind CSS v4, with no Node.js. Each page below is Markdown, with
                > every example's whole source and the API reference.

                Run the CLI with `dnx -y Blazix.Cli <command>`: `info --json` describes the project, `add <component>` copies
                components in, and `docs <component> --md` prints a page below.

                """);
            foreach (var group in pages.GroupBy(Section).OrderBy(group => group.Key switch { "Guides" => 0, "Components" => 1, "Charts" => 2, _ => 3 }))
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

        private static string Section(MarkdownPage page)
        {
            if (page.Route.StartsWith("/docs/components/", StringComparison.Ordinal))
            {
                return "Components";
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
                        var heading = Patterns.TrailingHash().Replace(Inline(element), "").Trim();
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
                    text.Append(Patterns.Whitespace().Replace(child.TextContent, " "));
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
            var rows = table.Rows.Select(row => row.Cells.Select(cell => Inline(cell).Trim().Replace("|", "\\|")).ToList()).ToList();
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
    }

    internal static partial class Patterns
    {
        // A page's route: the first line of a .razor file (ReadAllText drops a byte order mark). Not one quoted in a code sample.
        [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
        public static partial Regex Whitespace();

        // The anchor link's "#" at the end of a docs heading.
        [GeneratedRegex(@"#\s*$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
        public static partial Regex TrailingHash();

        [GeneratedRegex(@"\A@page ""([^""]+)""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
        public static partial Regex PageDirective();

        [GeneratedRegex(@"\b(?<attr>href|src)=""(?<url>[^""]*)""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
        public static partial Regex UrlAttribute();

        [GeneratedRegex(@"<script type=""importmap""[^>]*>(.*?)</script>", RegexOptions.Singleline, matchTimeoutMilliseconds: 1000)]
        public static partial Regex ImportMap();

        // The import map's paths: "./_framework/dotnet.js" and its fingerprinted target. Not its integrity hashes.
        [GeneratedRegex(@"""(\.?/?_(?:framework|content)/[^""]+)""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
        public static partial Regex JsonString();
    }
}
