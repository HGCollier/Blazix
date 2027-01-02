// A script, run with `dotnet run`: not native-compiled, which file-based apps are by default.
#:property PublishAot=false

// Keeps the registry's styles in step with shadcn/ui's:
//   dotnet run tools/Styles.cs -- vendor <commit>   reads shadcn's style files at <commit> into Setup/Styles/<style>.json
//   dotnet run tools/Styles.cs -- order             lists the classes in Tailwind's order, for add to sort by
//
// The components mark each styled part with a cn-* class (cn-button, cn-card-header), as shadcn's base registry does.
// A style's JSON gives each marker its classes, with Blazix's changes to shadcn's; add swaps the markers for the classes
// of the project's style, then sorts each class list as prettier-plugin-tailwindcss sorts shadcn's built registry. Run
// `order` again after vendoring or changing a component's classes: a class missing from the list goes first, as an
// unknown one does in prettier.

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

var root = Path.GetFullPath(Path.Combine(AppContext.GetData("EntryPointFileDirectoryPath") as string ?? ".", ".."));
var setup = Path.Combine(root, "src", "Blazix.Registry", "Setup");
var stylesDir = Path.Combine(setup, "Styles");
var timeout = TimeSpan.FromSeconds(5);
using var http = new HttpClient();
var jsonOptions = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
string[] styles = ["vega", "nova", "maia", "lyra", "mira", "luma", "rhea", "sera"];

// Markers whose left and right become start and end: Blazix wrote these parts with logical sides.
const string logicalSides = "cn-input-group-addon-align-inline-start|cn-input-group-addon-align-inline-end|cn-command-input-group";

// Blazix's changes to shadcn's style files, the same in every style: (marker, markers split by |, or * for all; pattern;
// replacement).
(string Rule, string Pattern, string Replacement)[] adaptations =
[
    // Blazix's fields and input groups set data-disabled as a plain attribute, not data-disabled="true".
    ("*", @"group-data-\[disabled=true\]", "group-data-disabled"),
    // Logical sides, which read the same in right-to-left apps.
    ("cn-command-shortcut", @"(?<![\w-])ml-auto\b", "ms-auto"),
    ("cn-input-group", @"\[&>input\]:pr-", "[&>input]:pe-"),
    ("cn-input-group", @"\[&>input\]:pl-", "[&>input]:ps-"),
    (logicalSides, @"(?<=^|[\s:])(-?[mp])l-", "$1s-"),
    (logicalSides, @"(?<=^|[\s:])(-?[mp])r-", "$1e-"),
    // An input group fades only when its control is disabled, not for any disabled child (a send button at rest).
    ("cn-input-group", @"(?<![\w-])has-disabled:", "has-[[data-slot=input-group-control]:disabled]:"),
    ("cn-input-group", @"\[popover\]_:disabled", "[popover]_[data-slot=input-group-control]:disabled"),
    // The radio's indicator fills the item, whatever size the style gives the item.
    ("cn-radio-group-indicator", @"(?<![\w-])size-4(\.5)?(?![\w.])", "size-full"),
];

switch (args)
{
    case ["vendor", var commit]:
        await Vendor(http, commit);
        return 0;
    case ["order"]:
        Order();
        return 0;
    default:
        await Console.Error.WriteLineAsync("usage: dotnet run tools/Styles.cs -- vendor <commit> | order");
        return 2;
}

async Task Vendor(HttpClient client, string commit)
{
    Directory.CreateDirectory(stylesDir);
    foreach (var style in styles)
    {
        var path = $"apps/v4/registry/styles/style-{style}.css";
        var css = Adapt(await client.GetStringAsync($"https://raw.githubusercontent.com/shadcn-ui/ui/{commit}/{path}"));
        var markers = new JsonObject();
        foreach (var (marker, classes) in Map(css))
        {
            markers[marker] = classes;
        }
        var json = new JsonObject
        {
            ["source"] = $"shadcn/ui's {style} style ({path} at {commit[..Math.Min(7, commit.Length)]}), MIT License, Copyright (c) 2023 shadcn. "
                + "Written by tools/Styles.cs, which lists Blazix's changes to it: run that, don't edit this.",
            ["markers"] = markers,
        };
        var file = Path.Combine(stylesDir, $"{style}.json");
        await File.WriteAllTextAsync(file, json.ToJsonString(jsonOptions).ReplaceLineEndings("\n") + "\n");
        Console.WriteLine(Path.GetRelativePath(root, file));
    }
}

// Each marker's classes, as shadcn's createStyleMap reads a style file: a rule styles the last marker its selector names,
// and a later rule's classes go ahead of an earlier one's. Unlike createStyleMap, a selector's conditions stay, as an
// arbitrary variant on each class: createStyleMap drops them, so that vega's .cn-card-content:has(> [data-slot=...])
// rule makes every card's content a flex column in the files shadcn's add writes, though shadcn's style file and
// preview make only the questionnaire's one.
List<(string Marker, string Classes)> Map(string css)
{
    var map = new List<(string Marker, string Classes)>();
    css = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline, timeout);
    var rules = Regex.Matches(css, @"(?<selector>[^{}]+)\{(?<body>\s*(?:@apply[^;{}]*;?\s*)+)\}", RegexOptions.None, timeout);
    foreach (var rule in rules.Select(m => m.Groups))
    {
        var classes = string.Join(' ', Regex.Matches(rule["body"].Value, "@apply([^;{}]*)", RegexOptions.None, timeout)
            .Select(m => m.Groups[1].Value.Trim()));
        foreach (var selector in SplitSelectors(rule["selector"].Value))
        {
            var plain = selector.Replace("&", "").Trim();
            if (Regex.Matches(plain, @"(?<![\w-])cn-[\w-]+", RegexOptions.None, timeout).LastOrDefault() is not { } subject)
            {
                continue;
            }
            var ruleClasses = plain == "." + subject.Value ? classes : Conditional(plain, subject.Value, classes);
            var at = map.FindIndex(x => x.Marker == subject.Value);
            if (at < 0)
            {
                map.Add((subject.Value, ruleClasses));
            }
            else
            {
                map[at] = (subject.Value, $"{ruleClasses} {map[at].Classes}");
            }
        }
    }
    return map;
}

// The classes with the selector as an arbitrary variant, & in place of the marker: .cn-a:has(> [x]) gives
// [&:has(>[x])]:flex.
string Conditional(string selector, string marker, string classes)
{
    var condition = Regex.Replace(selector.Replace("." + marker, "&"), @"\s*([>~+])\s*", "$1", RegexOptions.None, timeout)
        .Replace(' ', '_');
    return string.Join(' ', classes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(c => $"[{condition}]:{c}"));
}

// Commas between selectors, not the ones inside :has(...) or :is(...).
static IEnumerable<string> SplitSelectors(string selectors)
{
    var depth = 0;
    var from = 0;
    for (var i = 0; i < selectors.Length; i++)
    {
        depth += selectors[i] switch { '(' or '[' => 1, ')' or ']' => -1, _ => 0 };
        if (selectors[i] != ',' || depth != 0)
        {
            continue;
        }
        yield return selectors[from..i].Trim();
        from = i + 1;
    }
    yield return selectors[from..].Trim();
}

string Adapt(string css) =>
    Regex.Replace(css, @"(\.(cn-[\w-]+)[^{]*\{\s*@apply )([^;{}]*)", m =>
    {
        var body = m.Groups[3].Value;
        foreach (var (rule, pattern, replacement) in adaptations)
        {
            if (rule == "*" || rule.Split('|').Contains(m.Groups[2].Value))
            {
                body = Regex.Replace(body, pattern, replacement, RegexOptions.None, timeout);
            }
        }
        return m.Groups[1].Value + body;
    }, RegexOptions.None, timeout);

// Tailwind writes its utilities in the order prettier-plugin-tailwindcss sorts by, so the order a class's rule comes
// in Tailwind's output is its place in a sorted list. Every class a style applies and every word in a component's
// files goes in; the ones Tailwind makes no rule for are left out.
void Order()
{
    var tokens = new SortedSet<string>(StringComparer.Ordinal);
    foreach (var style in styles)
    {
        var markers = JsonNode.Parse(File.ReadAllText(Path.Combine(stylesDir, $"{style}.json")))!["markers"]!.AsObject();
        foreach (var (_, classes) in markers)
        {
            tokens.UnionWith(((string)classes!).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
    }
    foreach (var file in Directory.EnumerateFiles(Path.Combine(setup, "..", "Components"), "*.*", SearchOption.AllDirectories)
                 .Where(f => f.EndsWith(".razor", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal)))
    {
        // Every word between quotes and spaces: a class list inside class="@Cn("…")" has quotes on both sides.
        tokens.UnionWith(File.ReadAllText(file).Split([' ', '"', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries));
    }

    var work = Directory.CreateTempSubdirectory("blazix-order-");
    try
    {
        File.WriteAllLines(Path.Combine(work.FullName, "tokens.txt"), tokens);
        var vendor = Path.Combine(setup, "Vendor").Replace('\\', '/');
        File.WriteAllText(Path.Combine(work.FullName, "input.css"), $"""
            @import "tailwindcss" source(none);
            @import "{vendor}/tw-animate.css";
            @import "{vendor}/variants.css";
            @import "{setup.Replace('\\', '/')}/theme.css";
            @source "./tokens.txt";
            """);
        var output = Path.Combine(work.FullName, "out.css");
        using (var tailwind = Process.Start(new ProcessStartInfo(TailwindPath(), ["--input", "input.css", "--output", output])
               {
                   WorkingDirectory = work.FullName, RedirectStandardError = true,
               })!)
        {
            var error = tailwind.StandardError.ReadToEnd();
            tailwind.WaitForExit();
            if (tailwind.ExitCode != 0)
            {
                throw new InvalidOperationException($"tailwindcss exited with {tailwind.ExitCode}: {error}");
            }
        }

        var css = File.ReadAllText(output);
        var body = css[css.IndexOf("@layer utilities", StringComparison.Ordinal)..];
        var ordered = tokens
            .Select(token => (token, at: RuleIndex(body, token)))
            .Where(x => x.at >= 0)
            .OrderBy(x => x.at)
            .Select(x => x.token)
            .ToList();
        var path = Path.Combine(stylesDir, "class-order.txt");
        File.WriteAllText(path, string.Join("\n", ordered) + "\n");
        Console.WriteLine($"{ordered.Count} of {tokens.Count} words are classes: {Path.GetRelativePath(root, path)}");
    }
    finally
    {
        work.Delete(recursive: true);
    }
}

// Where the class's own rule starts: its escaped selector, not inside :where(), which is how other rules name a
// group/ or peer marker (except space-x-* and divide-*, whose rules are :where(.space-x-2 > :not(:last-child))).
static int RuleIndex(string css, string token)
{
    var selector = "." + Escape(token);
    for (var from = 0; ;)
    {
        var at = css.IndexOf(selector, from, StringComparison.Ordinal);
        if (at < 0)
        {
            return -1;
        }
        var end = at + selector.Length;
        var whole = end >= css.Length || !(char.IsAsciiLetterOrDigit(css[end]) || css[end] is '_' or '-' or '\\');
        var marker = at >= 7 && css.AsSpan(at - 7, 7) is ":where(" && !css.AsSpan(end).StartsWith(" > :not(");
        if (whole && !marker)
        {
            return at;
        }
        from = at + 1;
    }
}

// A class name as a CSS selector writes it: ASCII punctuation backslash-escaped, a leading digit as a code point.
static string Escape(string token)
{
    var sb = new StringBuilder();
    foreach (var c in token)
    {
        if (char.IsAsciiLetterOrDigit(c) || c is '_' or '-' || c > 0x7f)
        {
            sb.Append(c);
        }
        else
        {
            sb.Append('\\').Append(c);
        }
    }
    var escaped = sb.ToString();
    return escaped.Length > 0 && char.IsAsciiDigit(escaped[0]) ? $"\\3{escaped[0]} {escaped[1..]}" : escaped;
}

static string TailwindPath()
{
    // The names Tailwind.targets downloads.
    var arch = RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();
    var asset = $"tailwindcss-linux-{arch}";
    if (OperatingSystem.IsWindows())
    {
        asset = "tailwindcss-windows-x64.exe";
    }
    else if (OperatingSystem.IsMacOS())
    {
        asset = $"tailwindcss-macos-{arch}";
    }
    var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "tailwindcss", "4.3.5", asset);
    return File.Exists(path) ? path : throw new FileNotFoundException("Build the docs once to download Tailwind CSS 4.3.5.", path);
}
