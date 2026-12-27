using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blazix.Cli.Registries;

/// <summary>
/// A registry:font item's <c>font</c>, in shadcn's format. Its files come from Fontsource, as init's fonts do and shadcn's
/// outside Next.js. <c>provider</c>, <c>import</c> and <c>subsets</c> are for Next.js, so they're read by nothing here.
/// </summary>
/// <param name="Family">The CSS font family: <c>'Lora Variable', serif</c>.</param>
/// <param name="Variable">The token it sets, without its dashes: <c>font-serif</c>, which is the utility's name too.</param>
/// <param name="Selector">What the font is given to; null for nothing but the utility.</param>
/// <param name="Package">The Fontsource package: <c>@fontsource-variable/lora</c>.</param>
/// <param name="Version">Its version; null for the latest.</param>
/// <param name="Weights">The weights to take of a font that isn't variable; empty for the package's own, which is 400.</param>
internal sealed partial record SharedFont(string Family, string Variable, string? Selector, string Package, string? Version, string[] Weights)
{
    // The tokens of an app's body font, which shadcn gives html when the item doesn't say otherwise.
    private static readonly string[] BodyVariables = ["font-sans", "font-serif", "font-mono"];

    public bool IsBody => Selector == "html" && BodyVariables.Contains(Variable);

    /// <param name="json">The item's <c>font</c>.</param>
    /// <param name="item">The item's name, which says the package when <c>dependency</c> doesn't.</param>
    /// <param name="fail">Called for each problem.</param>
    public static SharedFont? Read(JsonNode? json, string? item, Action<string, string?> fail)
    {
        if (json is not JsonObject font)
        {
            fail(json is null ? "\"font\" is missing" : "\"font\" isn't an object", "A registry:font item needs one: \"font\": { \"family\": \"'Lora Variable', serif\", \"variable\": \"--font-serif\" }.");
            return null;
        }
        var family = Text("family");
        if (family is null || !CssText.IsMatch(family))
        {
            fail(family is null ? "font has no \"family\"" : $"font's family \"{family}\" can't be a CSS font family", "Write it as CSS does: 'Lora Variable', serif.");
        }
        var variable = Text("variable");
        if (variable is null || !FontVariable.IsMatch(variable))
        {
            fail(variable is null ? "font has no \"variable\"" : $"font's variable \"{variable}\" isn't a Tailwind font", "Use --font-sans, --font-serif, --font-mono, --font-heading, or a --font- name of your own.");
        }
        var selector = Text("selector");
        if (selector is not null && !CssText.IsMatch(selector))
        {
            fail($"font's selector \"{selector}\" isn't a CSS selector", "Use one such as h1, h2.");
        }
        var dependency = Text("dependency") ?? $"@fontsource-variable/{(item ?? "").Replace("font-", "", StringComparison.Ordinal)}";
        var package = FontsourcePackage.Match(dependency);
        if (!package.Success)
        {
            fail($"font's dependency \"{dependency}\" isn't a Fontsource package", "Find the font at https://fontsource.org, and use @fontsource-variable/lora, or @fontsource/poppins for one that isn't variable.");
        }
        string[] weights = [];
        if (font["weight"] is JsonArray array && array.All(w => w?.GetValueKind() == JsonValueKind.String && Weight.IsMatch(w.GetValue<string>())))
        {
            weights = [.. array.Select(w => (string)w!).Distinct()];
        }
        else if (font["weight"] is not null)
        {
            fail("font's weight isn't a list of weights", "Write them as text: [\"400\", \"700\"].");
        }
        if (family is null || variable is null || !package.Success)
        {
            return null;
        }
        var token = variable[2..];
        return new SharedFont(family, token, selector ?? (BodyVariables.Contains(token) ? "html" : null), package.Groups["id"].Value,
            package.Groups["version"] is { Success: true, Value: var version } ? version : null, weights);

        string? Text(string key)
        {
            if (font[key] is not { } node)
            {
                return null;
            }
            if (node is JsonValue value && value.TryGetValue<string>(out var text))
            {
                return text.Trim();
            }
            fail($"font's \"{key}\" isn't text", null);
            return null;
        }
    }

    /// <summary>The font to download: one of init's, at the version and hash the CLI has, or npm's for any other.</summary>
    public Font Resolve(string title)
    {
        var id = Package[(Package.IndexOf('/') + 1)..];
        var known = Fonts.Names.Select(Fonts.Get).FirstOrDefault(font => font.Package == Package);
        if (known is not null && (Version is null || Version == known.Version))
        {
            return known with { Family = Family };
        }
        JsonObject? npm;
        try
        {
            npm = JsonNode.Parse(RegistryHttp.Get(new Uri($"https://registry.npmjs.org/{Package}/{Version ?? "latest"}"), "application/json")) as JsonObject;
        }
        catch (RegistryHttpException ex) when (ex.Status == System.Net.HttpStatusCode.NotFound)
        {
            throw new CliException($"npm has no {Package}{(Version is null ? "" : $" {Version}")}, which the {title} font comes from");
        }
        catch (JsonException)
        {
            npm = null;
        }
        if ((string?)npm?["version"] is not { } version || (string?)npm["dist"]?["integrity"] is not { } integrity || !ExactVersion.IsMatch(version))
        {
            throw new CliException($"npm's answer for {Package} has no version and hash");
        }
        // Not the folder of init's font of the same name, which is another package's.
        var kind = Package.StartsWith("@fontsource/", StringComparison.Ordinal) ? "static" : "variable";
        var name = Fonts.Names.Contains(id) && known is null ? $"{id}-{kind}" : id;
        // The package too, so a header in theme.css can't be taken for init's font.
        return new Font(name, $"{title} ({Package})", "", Family, "--" + Variable, Package, version, integrity, (string?)npm["license"] ?? "see its LICENSE");
    }

    // What can't end the declaration, or the rule, it's written in.
    [GeneratedRegex(@"^[^;{}\r\n]+\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CssText { get; }

    [GeneratedRegex(@"^--font-[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FontVariable { get; }

    [GeneratedRegex(@"^(?<id>@fontsource(?:-variable)?/[a-z0-9]+(?:-[a-z0-9]+)*)(?:@(?<version>\d+\.\d+\.\d+))?\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FontsourcePackage { get; }

    [GeneratedRegex(@"^[1-9]00\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Weight { get; }

    [GeneratedRegex(@"^\d+\.\d+\.\d+\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ExactVersion { get; }
}
