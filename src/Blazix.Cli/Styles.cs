using System.Collections.Frozen;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Blazix.Registry;

namespace Blazix.Cli;

/// <summary>
/// Gives components the classes of the project's style, like shadcn's transform-style-map: the registry marks each styled
/// part with a cn-* class (<c>cn-button</c>, <c>cn-card-header</c>), and a style's map (Setup/Styles/nova.json, read from
/// shadcn's style file by tools/Styles.cs) says which classes each marker stands for. A string with markers gets those classes merged in ahead of its own, so its
/// own win a conflict, and loses the markers; then its classes are sorted as shadcn's built registry sorts them.
/// </summary>
internal static partial class Styles
{
    /// <summary>The styles, as shadcn's create lists them; nova is the default.</summary>
    private static readonly string[] Names = ["vega", "nova", "maia", "lyra", "mira", "luma", "rhea", "sera"];

    public const string Default = "nova";

    // Markers that stay for a later step: the heading font (Theme), and icons that turn in right-to-left apps (Rtl).
    private static readonly FrozenSet<string> Kept = FrozenSet.ToFrozenSet(["cn-font-heading", Rtl.FlipMarker], StringComparer.Ordinal);

    private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> Maps = new(StringComparer.Ordinal);

    private static readonly Lazy<FrozenDictionary<string, int>> Order = new(() =>
        Registry.Read("Setup/Styles/class-order.txt")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select((token, index) => (token, index))
            .ToFrozenDictionary(x => x.token, x => x.index, StringComparer.Ordinal));

    /// <summary>The style named, or an error that lists them.</summary>
    public static string Pick(string? name) =>
        Names.Contains(name ?? Default, StringComparer.Ordinal)
            ? name ?? Default
            : throw new CliException($"unknown style '{name}'. Available: {string.Join(", ", Names)}");

    /// <summary>The menu color named, or an error that lists them.</summary>
    public static string PickMenuColor(string? name) =>
        StyleMarkers.MenuColors.Contains(name ?? DefaultMenuColor, StringComparer.Ordinal)
            ? name ?? DefaultMenuColor
            : throw new CliException($"unknown menu color '{name}'. Available: {string.Join(", ", StyleMarkers.MenuColors)}");

    public const string DefaultMenuColor = "default";

    /// <summary>
    /// The source with each string that has markers given <paramref name="style"/>'s classes, and its menus
    /// <paramref name="menuColor"/>. A string continued with + on the next lines is one class list.
    /// </summary>
    public static string Inline(string source, string style, string menuColor = DefaultMenuColor)
    {
        var map = Map(style);
        var spans = Spans(source);
        var sb = new StringBuilder(source);
        foreach (var (start, end) in spans.OrderByDescending(s => s.Start))
        {
            var parts = Part.Matches(source[start..end]).Select(m => m.Groups[1].Value).ToList();
            var text = string.Join("", parts);
            var classes = Sort(StyleMarkers.Expand(text, map, menuColor, Kept.Contains, ClassNames.Cn));
            if (classes.Count == 0 && Empty(source, start, end) is var (emptyFrom, emptyTo))
            {
                sb.Remove(emptyFrom, emptyTo - emptyFrom);
                continue;
            }
            var (from, written) = Write(source, start, end, classes, parts.Count > 1);
            sb.Remove(from, end - from).Insert(from, written);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Every style's markers as CSS rules under the style's class, as shadcn's style files (registry/styles/style-nova.css)
    /// write them, for the docs' create page: its preview keeps the markers, and changes style with the class on
    /// <c>&lt;body&gt;</c>, as shadcn's does.
    /// </summary>
    public static string PreviewCss()
    {
        var css = new StringBuilder();
        foreach (var style in Names)
        {
            css.Append(".style-").Append(style).Append(" {\n");
            foreach (var (marker, classes) in Map(style).Where(m => m.Value.Length > 0))
            {
                css.Append("  .").Append(marker).Append(" {\n    @apply ").Append(classes).Append(";\n  }\n");
            }
            css.Append("}\n");
        }
        return css.ToString();
    }

    // The strings with markers to give classes.
    private static List<(int Start, int End)> Spans(string source)
    {
        var spans = new List<(int Start, int End)>();
        foreach (Match marker in Marker.Matches(source))
        {
            if (Kept.Contains(marker.Value) || spans.Any(s => marker.Index > s.Start && marker.Index < s.End)
                || FindSpan(source, marker.Index) is not { } span)
            {
                continue;
            }
            spans.Add(span);
        }
        return spans;
    }

    /// <summary>
    /// Classes in prettier-plugin-tailwindcss's order (Tailwind's, as tools/Styles.cs lists it): ones Tailwind doesn't
    /// know first, as they were, then the rest.
    /// </summary>
    private static List<string> Sort(IEnumerable<string> classes)
    {
        var order = Order.Value;
        var list = classes.ToList();
        return [.. list.Where(c => !order.ContainsKey(c)), .. list.Where(order.ContainsKey).OrderBy(c => order[c])];
    }

    /// <summary>Each marker's classes in <paramref name="style"/>.</summary>
    private static IReadOnlyDictionary<string, string> Map(string style)
    {
        lock (Maps)
        {
            if (Maps.TryGetValue(style, out var cached))
            {
                return cached;
            }
            var markers = JsonNode.Parse(Registry.Read($"Setup/Styles/{style}.json"))!["markers"]!.AsObject();
            return Maps[style] = markers.ToDictionary(m => m.Key, m => (string)m.Value!, StringComparer.Ordinal);
        }
    }

    // The string around the marker: its quotes on the same line, joined with the strings it's concatenated with.
    private static (int Start, int End)? FindSpan(string source, int at)
    {
        var lineStart = source.LastIndexOf('\n', at) + 1;
        var lineEnd = source.IndexOf('\n', at) is var e and >= 0 ? e : source.Length;
        var open = source.LastIndexOf('"', at, at - lineStart + 1);
        var close = source.IndexOf('"', at, lineEnd - at);
        if (open < 0 || close < 0)
        {
            return null;
        }
        var start = open;
        while (PreviousPart(source, start) is { } previous)
        {
            start = previous;
        }
        var end = close + 1;
        while (After.Match(source, end) is { Success: true } after && after.Index == end)
        {
            end = source.IndexOf('"', after.Index + after.Length) + 1;
        }
        return (start, end);
    }

    // The opening quote of the string this one continues ("…" + before it), if any.
    private static int? PreviousPart(string source, int open)
    {
        var i = open - 1;
        while (i >= 0 && char.IsWhiteSpace(source[i]))
        {
            i--;
        }
        if (i < 0 || source[i] != '+')
        {
            return null;
        }
        i--;
        while (i >= 0 && char.IsWhiteSpace(source[i]))
        {
            i--;
        }
        if (i <= 0 || source[i] != '"')
        {
            return null;
        }
        var previous = source.LastIndexOf('"', i - 1);
        return previous >= 0 && source.IndexOf('\n', previous, i - previous) < 0 ? previous : null;
    }

    // What to remove when a string's classes come to nothing: the argument in Cn("", Class), or the attribute in
    // class="". Null when the empty string has to stay ("" in a switch arm).
    private static (int From, int To)? Empty(string source, int start, int end)
    {
        if (start >= 3 && source.AsSpan(start - 3, 3) is "Cn(" && source.AsSpan(end).StartsWith(", "))
        {
            return (start, end + 2);
        }
        var name = source.LastIndexOf(' ', Math.Max(start - 1, 0));
        return name >= 0 && Attribute.IsMatch(source[name..start]) ? (name, end) : null;
    }

    // The classes as C# strings: on one line if they fit in 120 columns, else wrapped with +, each line indented like the
    // string's first. A string after "=>" that doesn't fit starts on the next line, indented a step past the arm. A Razor
    // attribute (class="…") can't be concatenated, and a string that starts past column 60 has no room to wrap into, so
    // those stay one string.
    private static (int From, string Text) Write(string source, int start, int end, List<string> classes, bool multiline)
    {
        var joined = string.Join(' ', classes);
        var lineStart = source.LastIndexOf('\n', start) + 1;
        var column = start - lineStart;
        var attribute = start > 0 && source[start - 1] == '=';
        if (!multiline && (attribute || column > 60 || column + joined.Length + 3 <= 120))
        {
            return (start, $"\"{joined}\"");
        }
        var newline = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var from = start;
        var prefix = "";
        string indent;
        if (multiline)
        {
            indent = Continuation.Match(source[start..end]) is { Success: true } m ? m.Groups[1].Value : new string(' ', column);
        }
        else if (source[lineStart..start].TrimEnd().EndsWith("=>", StringComparison.Ordinal))
        {
            from = lineStart + source[lineStart..start].TrimEnd().Length;
            indent = new string(' ', source[lineStart..start].Length - source[lineStart..start].TrimStart().Length + 4);
            prefix = newline + indent;
            column = indent.Length;
        }
        else
        {
            indent = new string(' ', column);
        }
        var lines = new List<List<string>>();
        var line = new List<string>();
        var width = column;
        foreach (var token in classes)
        {
            // "…" + takes 4 columns past the classes.
            if (line.Count > 0 && width + string.Join(' ', line).Length + 1 + token.Length + 4 > 120)
            {
                lines.Add(line);
                line = [];
                width = indent.Length;
            }
            line.Add(token);
        }
        if (line.Count > 0)
        {
            lines.Add(line);
        }
        return (from, prefix + string.Join(" +" + newline + indent,
            lines.Select((l, i) => $"\"{string.Join(' ', l)}{(i < lines.Count - 1 ? " " : "")}\"")));
    }

    [GeneratedRegex("^ (?:class|Class)=$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Attribute { get; }

    [GeneratedRegex(@"(?<![\w-])cn-[\w-]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Marker { get; }

    [GeneratedRegex("\"((?:[^\"\\n\\\\]|\\\\.)*)\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Part { get; }

    // A + and a line break, then the next string.
    [GeneratedRegex("\\G\\s*\\+\\s*\\r?\\n\\s*\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex After { get; }

    [GeneratedRegex("\\+\\r?\\n([ \\t]*)\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Continuation { get; }
}
