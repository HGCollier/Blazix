using System.Globalization;
using System.Xml.Linq;
using Blazix.Docs.Components.Changelog;

namespace Blazix.Docs.Markdown;

/// <summary>The changelog's RSS feed, at /rss.xml as shadcn's is. docs/Prerender.cs saves it for GitHub Pages.</summary>
internal static class ChangelogFeed
{
    private const string Site = "https://blazix-ui.com";

    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";

    public static void MapChangelogFeed(this IEndpointRouteBuilder app) =>
        app.MapGet("/rss.xml", () => Results.Text(Feed(), "application/rss+xml; charset=utf-8"));

    private static string Feed()
    {
        var feed = new XElement("rss",
            new XAttribute("version", "2.0"),
            new XAttribute(XNamespace.Xmlns + "atom", Atom),
            new XElement("channel",
                new XElement("title", "Blazix Changelog"),
                new XElement("link", Site),
                new XElement("description", "Latest updates and announcements."),
                new XElement("language", "en-us"),
                new XElement(Atom + "link",
                    new XAttribute("href", Site + "/rss.xml"), new XAttribute("rel", "self"), new XAttribute("type", "application/rss+xml")),
                Release.All.Select(release => new XElement("item",
                    new XElement("title", release.Title),
                    new XElement("link", Site + release.Href),
                    new XElement("guid", Site + release.Href),
                    new XElement("description", release.Description),
                    new XElement("pubDate", release.Date.ToDateTime(TimeOnly.MinValue).ToString("R", CultureInfo.InvariantCulture))))));
        return $"""<?xml version="1.0" encoding="UTF-8"?>{"\n"}{feed}{"\n"}""";
    }
}
