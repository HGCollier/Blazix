using System.Text;
using System.Text.RegularExpressions;

namespace Blazix.Cli;

/// <summary>
/// The Bootstrap that dotnet new's Blazor templates come with, which init takes out: its utilities (<c>.border</c>,
/// <c>.rounded</c>, <c>.shadow</c>...) are <c>!important</c> and override Tailwind's, and the template's <c>app.css</c>
/// restyles links, buttons and form controls the components style themselves.
/// </summary>
internal static partial class Bootstrap
{
    /// <summary>What says an app.css is the templates': the full one has Bootstrap's buttons, and --empty's only its form rules.</summary>
    private static readonly string[] TemplateMarks = [".btn-primary", ".form-floating > .form-control-plaintext"];

    /// <summary>
    /// The template's <c>app.css</c> without its rules for Bootstrap and the controls the components style: the link color,
    /// <c>.btn-*</c>, <c>.form-*</c>, the validation outlines, the font and <c>code</c>'s color. The rest stays: the error UI,
    /// the error boundary, WebAssembly's loading progress. <paramref name="removed"/> gets the selectors taken out. A file
    /// that isn't the template's (none of <see cref="TemplateMarks"/>) comes back as it is.
    /// </summary>
    public static string StripTemplateRules(string css, List<string> removed)
    {
        if (!TemplateMarks.Any(mark => css.Contains(mark, StringComparison.Ordinal)))
        {
            return css;
        }
        var result = new StringBuilder(css.Length);
        foreach (var (text, selector) in TopLevelRules(css))
        {
            var normalized = selector is null ? null : Whitespace().Replace(selector, " ").Trim();
            if (normalized is not null && TemplateSelector().IsMatch(normalized))
            {
                removed.Add(normalized);
                continue;
            }
            result.Append(text);
        }
        // Rules taken out leave their blank lines behind: no more than one in a row.
        var newLine = css.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return BlankLines().Replace(result.ToString().Trim(), "$1$1") + newLine;
    }

    /// <summary>
    /// Removes the <c>&lt;link&gt;</c> to Bootstrap's stylesheet from the file, if it has one. Whether it did.
    /// </summary>
    public static bool RemoveLink(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }
        var text = File.ReadAllText(path);
        var stripped = LinkLine().Replace(text, "");
        if (stripped == text)
        {
            return false;
        }
        File.WriteAllText(path, stripped);
        return true;
    }

    /// <summary>
    /// The CSS's top-level parts: each rule or at-rule with the whitespace before it, and its selector (null for text
    /// that isn't a rule, such as a trailing comment). Comments and strings don't count braces.
    /// </summary>
    private static IEnumerable<(string Text, string? Selector)> TopLevelRules(string css)
    {
        int start = 0, depth = 0, i = 0;
        int? brace = null;
        while (i < css.Length)
        {
            var c = css[i];
            switch (c)
            {
                case '/' when i + 1 < css.Length && css[i + 1] == '*':
                    var commentEnd = css.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = commentEnd < 0 ? css.Length : commentEnd + 2;
                    continue;
                case '"' or '\'':
                    var stringEnd = css.IndexOf(c, i + 1);
                    i = stringEnd < 0 ? css.Length : stringEnd + 1;
                    continue;
                case '{':
                    if (depth == 0)
                    {
                        brace = i;
                    }
                    depth++;
                    break;
                case '}' when depth > 0:
                    depth--;
                    break;
            }
            var ends = depth == 0 && ((c == '}' && brace is not null) || c == ';');
            if (ends)
            {
                var stop = i + 1;
                var selector = brace is { } open ? StripComments(css[start..open]) : null;
                yield return (css[start..stop], selector);
                start = stop;
                brace = null;
            }
            i++;
        }
        if (start < css.Length)
        {
            yield return (css[start..], null);
        }
    }

    private static string StripComments(string text) => Comment().Replace(text, "");

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Comment();

    /// <summary>
    /// The template's rules that clash with the components: Bootstrap's classes, the link color, the font, Blazor's
    /// validation classes and the color of <c>code</c>.
    /// </summary>
    [GeneratedRegex(@"\.(btn|form-|nav-link|darker-border-checkbox)|\.(valid|invalid|validation-message)\b|^(html, body|code)$",
        RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TemplateSelector();

    [GeneratedRegex(@"(\r?\n)(?:[ \t]*\r?\n){2,}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BlankLines();

    [GeneratedRegex(@"^[ \t]*<link\b[^>]*(?<![\w-])bootstrap(?:-grid|-reboot|-utilities)?(?:\.rtl)?(?:\.min)?\.css\b[^>]*>[ \t]*\r?\n", RegexOptions.Multiline | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LinkLine();
}
