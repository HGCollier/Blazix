using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blazix.Cli;

/// <param name="Name">The font's name in fonts.json and on the command line: <c>geist</c>, <c>jetbrains-mono</c>.</param>
/// <param name="Type"><c>sans</c>, <c>serif</c> or <c>mono</c>.</param>
/// <param name="Family">The CSS font family, with its generic fallback: <c>'Geist Variable', sans-serif</c>.</param>
/// <param name="Variable">The token it sets as the body font: <c>--font-sans</c>, <c>--font-serif</c> or <c>--font-mono</c>.</param>
/// <param name="Package">The Fontsource package shadcn installs it from, whose files init copies: <c>@fontsource-variable/geist</c>.</param>
/// <param name="Integrity">npm's Subresource Integrity hash of the package's tarball at <paramref name="Version"/>.</param>
internal sealed record Font(string Name, string Title, string Type, string Family, string Variable, string Package, string Version, string Integrity, string License);

/// <summary>
/// The fonts init can give the components, and fonts installs for anything else (a typeset): self-hosted, as shadcn's init
/// does for an app without next/font. Each comes from its Fontsource package on npm, at the version fonts.json pins and
/// checked against its hash: the variable font's files go into wwwroot/fonts/&lt;name&gt; and their @font-face rules into
/// Styles/Fonts/&lt;name&gt;.css.
/// </summary>
internal static partial class Fonts
{
    private static readonly Lazy<Dictionary<string, Font>> Catalog = new(() =>
        JsonNode.Parse(Registry.Read("Setup/fonts.json"))!["fonts"]!.AsObject().ToDictionary(kv => kv.Key, kv => new Font(
            kv.Key, (string)kv.Value!["title"]!, (string)kv.Value["type"]!, (string)kv.Value["family"]!, (string)kv.Value["variable"]!,
            (string)kv.Value["package"]!, (string)kv.Value["version"]!, (string)kv.Value["integrity"]!, (string)kv.Value["license"]!)));

    public static IEnumerable<string> Names => Catalog.Value.Keys;

    public static Font Get(string name) => Catalog.Value[name];

    /// <summary>A font's files as init and fonts write them: the @font-face rules, and each file by its path in the styles project.</summary>
    public sealed record Files(string Css, Dictionary<string, byte[]> Assets);

    /// <summary>
    /// Downloads the font's package and takes what the app serves from it: the font files its index.css (the variable
    /// font at normal style, every subset, as importing the package gives you) uses, as WOFF2 only, and the license.
    /// <paramref name="importedBy"/> says in the CSS's header comment what imports it.
    /// <paramref name="assetPath"/> is where the browser finds the project's wwwroot (<see cref="Project.AssetPath"/>).
    /// With <paramref name="weights"/>, a font that isn't variable comes in those rather than index.css's 400.
    /// </summary>
    public static Files Download(Font font, HttpClient http, string importedBy, string assetPath, params string[] weights)
    {
        var url = $"https://registry.npmjs.org/{font.Package}/-/{font.Package[(font.Package.IndexOf('/') + 1)..]}-{font.Version}.tgz";
        byte[] tarball;
        try
        {
            using var response = http.Send(new HttpRequestMessage(HttpMethod.Get, url));
            response.EnsureSuccessStatusCode();
            using var body = new MemoryStream();
            response.Content.ReadAsStream().CopyTo(body);
            tarball = body.ToArray();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new CliException($"couldn't download the {font.Title} font ({url}): {ex.Message.TrimEnd('.')}. Downloading a font needs the network; run the command again once you're online");
        }
        var hash = "sha512-" + Convert.ToBase64String(SHA512.HashData(tarball));
        if (hash != font.Integrity)
        {
            throw new CliException($"the {font.Title} font downloaded from {url} doesn't match its hash ({font.Integrity}), so it wasn't used");
        }

        var entries = new Dictionary<string, byte[]>();
        using (var gzip = new GZipStream(new MemoryStream(tarball), CompressionMode.Decompress))
        using (var tar = new TarReader(gzip))
        {
            while (tar.GetNextEntry() is { } entry)
            {
                if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) || entry.DataStream is not { } data)
                {
                    continue;
                }
                using var copy = new MemoryStream();
                data.CopyTo(copy);
                entries[entry.Name] = copy.ToArray();
            }
        }

        string[] sheets = weights.Length == 0 || font.Package.StartsWith("@fontsource-variable/", StringComparison.Ordinal) ? ["index.css"] : [.. weights.Select(w => w + ".css")];
        var index = string.Join("\n", sheets.Select(sheet => entries.TryGetValue("package/" + sheet, out var bytes)
            ? Encoding.UTF8.GetString(bytes)
            : throw new CliException($"the {font.Title} font's package ({font.Package} {font.Version}) has no {sheet}")));
        var assets = new Dictionary<string, byte[]>();
        var css = WoffFallback.Replace(index, "");
        css = FileUrl.Replace(css, m =>
        {
            var file = m.Groups["file"].Value;
            if (!entries.TryGetValue("package/files/" + file, out var bytes))
            {
                throw new CliException($"the {font.Title} font's package ({font.Package} {font.Version}) has no files/{file}");
            }
            assets[$"wwwroot/fonts/{font.Name}/{file}"] = bytes;
            // Relative to the app's wwwroot/app.css, which Tailwind compiles this into: it leaves url()s as they are.
            return $"url({assetPath}fonts/{font.Name}/{file})";
        });
        if (entries.TryGetValue("package/LICENSE", out var license))
        {
            assets[$"wwwroot/fonts/{font.Name}/LICENSE"] = license;
        }
        // Written with \n whatever this file's line endings are, as the package's CSS is.
        var header = $"/*\n  {font.Title}: the @font-face rules of {font.Package} {font.Version} ({string.Join(", ", sheets)}), with its WOFF2 files and license\n"
            + $"  in wwwroot/fonts/{font.Name} ({font.License}). Written by blazix; {importedBy}.\n*/\n\n";
        return new Files(header + css.TrimStart(), assets);
    }

    [GeneratedRegex(@",\s*url\(\./files/[^)]+\.woff\) format\('woff'\)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WoffFallback { get; }

    [GeneratedRegex(@"url\(\./files/(?<file>[^)/]+\.woff2)\)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FileUrl { get; }
}
