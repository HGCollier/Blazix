using System.Globalization;
using System.Text.RegularExpressions;

namespace Blazix.Docs.Components.Changelog;

/// <summary>A release's notes: a file in Changelog/, named after its version, which the GitHub release has too.</summary>
/// <param name="Version">As NuGet has it: "0.10.0", or "1.0.0-rc.1" for a prerelease.</param>
/// <param name="Text">The notes, as Markdown, with the pull requests and issues they name linked.</param>
public sealed partial record Release(string Version, string Name, DateOnly Date, string Description, string Text)
{
    private const string ResourceFolder = "changelog/";

    /// <summary>Every release, the latest first.</summary>
    public static readonly IReadOnlyList<Release> All =
    [
        .. typeof(Release).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourceFolder, StringComparison.Ordinal))
            .Select(Read)
            .OrderByDescending(release => Core(release.Version))
            // A version comes after its own prereleases, and rc.10 after rc.9.
            .ThenBy(release => release.Version.Contains('-'))
            .ThenByDescending(release => release.Date)
            .ThenByDescending(release => PrereleaseNumber(release.Version)),
    ];

    /// <summary>The version and what it's about: "0.10.0 - Blocks".</summary>
    public string Title => $"{Version} - {Name}";

    /// <summary>Its page's last segment. Without dots, which hosts read as a file's extension: "v0-10-0".</summary>
    public string Slug => $"v{Version}".Replace('.', '-');

    public string Href => $"/docs/changelog/{Slug}";

    /// <summary>The date as the pages show it: "December 9, 2026".</summary>
    public string DateText => Date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);

    public static Release? Find(string slug) => All.FirstOrDefault(release => release.Slug == slug);

    private static Version Core(string version) => System.Version.Parse(version.Split('-')[0]);

    private static int PrereleaseNumber(string version) =>
        int.TryParse(version[(version.LastIndexOf('.') + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;

    private static Release Read(string resource)
    {
        using var stream = typeof(Release).Assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var file = FrontMatter().Match(reader.ReadToEnd().ReplaceLineEndings("\n"));
        if (!file.Success)
        {
            throw new InvalidOperationException($"{resource} doesn't start with its title, date and description.");
        }
        var date = DateOnly.ParseExact(file.Groups["date"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var version = resource[ResourceFolder.Length..^".md".Length];
        return new Release(version, file.Groups["title"].Value, date, file.Groups["description"].Value,
            Reference().Replace(file.Groups["text"].Value, "[$0](https://github.com/HGCollier/Blazix/issues/$1)"));
    }

    [GeneratedRegex(@"\A---\ntitle: (?<title>[^\n]+)\ndate: (?<date>[^\n]+)\ndescription: (?<description>[^\n]+)\n---\n(?<text>.*)\z", RegexOptions.Singleline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FrontMatter();

    // A pull request or an issue, which GitHub links in its copy of the notes: #59. An issue's URL goes to the pull request
    // when the number is one.
    [GeneratedRegex(@"(?<![\w/&\[])#(\d+)\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Reference();
}
