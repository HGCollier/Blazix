using System.Net;
using System.Reflection;
using AngleSharp.Html.Parser;
using Blazix.Docs.Components.Charts;
using Microsoft.AspNetCore.Components;

namespace Blazix.Docs.Markdown;

/// <summary>
/// Serves the docs as Markdown for agents and the CLI (blazix docs &lt;item&gt; --md): each page of the docs and the
/// charts gallery at its route plus <c>.md</c> (/docs/components/button.md), llms.txt listing them, and llms-full.txt
/// with all of them.
/// Each is converted from the page this app renders, fetched from the app itself, so it's what the page shows. Locally
/// they're served as you edit; docs/Prerender.cs saves them for GitHub Pages.
/// </summary>
internal static class MarkdownPages
{
    private const string ClientName = "markdown";

    public static void AddMarkdownPages(this IServiceCollection services) =>
        services.AddHttpClient(ClientName, client => client.Timeout = TimeSpan.FromSeconds(60));

    public static void MapMarkdownPages(this IEndpointRouteBuilder app)
    {
        app.MapGet("/{*path:regex(^(docs|charts).*\\.md$)}", async (string path, HttpContext context, IHttpClientFactory clients) =>
        {
            var page = await FetchAsync(clients, context, "/" + path[..^".md".Length]);
            return page is null ? Results.NotFound() : Results.Text(page.Text, "text/markdown; charset=utf-8");
        })
            // Ahead of the pages' own routes: /charts/{Type} would take /charts/area.md for a chart type.
            .WithOrder(-1);
        app.MapGet("/llms.txt", async (HttpContext context, IHttpClientFactory clients) =>
            Results.Text(DocsMarkdown.Index(await FetchAllAsync(clients, context)), "text/plain; charset=utf-8"));
        app.MapGet("/llms-full.txt", async (HttpContext context, IHttpClientFactory clients) =>
            Results.Text(DocsMarkdown.Full(await FetchAllAsync(clients, context)), "text/plain; charset=utf-8"));
    }

    /// <summary>
    /// The pages llms.txt lists, by route: every page of the docs, and each tab of the gallery. Not /charts, which
    /// is its first tab again.
    /// </summary>
    private static IEnumerable<string> Routes() =>
        typeof(DocsServices).Assembly.GetTypes()
            .Where(type => type.IsAssignableTo(typeof(IComponent)))
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(attribute => attribute.Template)
            .Where(route => route.StartsWith("/docs", StringComparison.Ordinal) && !route.Contains('{'))
            .Concat(ChartsCatalog.Groups.Select(group => $"/charts/{group.Type}"))
            .Distinct(StringComparer.Ordinal);

    private static async Task<List<MarkdownPage>> FetchAllAsync(IHttpClientFactory clients, HttpContext context)
    {
        var pages = new List<MarkdownPage>();
        await Parallel.ForEachAsync(Routes(), new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = context.RequestAborted },
            async (route, _) =>
            {
                if (await FetchAsync(clients, context, route) is { } page)
                {
                    lock (pages)
                    {
                        pages.Add(page);
                    }
                }
            });
        return [.. pages.OrderBy(page => page.Route, StringComparer.Ordinal)];
    }

    /// <summary>The page at <paramref name="route"/> as Markdown. Null for a route with no page, and for a page that isn't one of the docs.</summary>
    private static async Task<MarkdownPage?> FetchAsync(IHttpClientFactory clients, HttpContext context, string route)
    {
        // This app, on the port the request came in on: not the request's Host header, which the client chooses.
        var url = new Uri($"{context.Request.Scheme}://localhost:{context.Connection.LocalPort}{context.Request.PathBase}{route}");
        using var client = clients.CreateClient(ClientName);
        using var response = await client.GetAsync(url, context.RequestAborted);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return null;
        }
        var html = await response.Content.ReadAsStringAsync(context.RequestAborted);
        var document = await new HtmlParser().ParseDocumentAsync(html, context.RequestAborted);
        return DocsMarkdown.FromPage(document, route);
    }
}
