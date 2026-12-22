using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;

namespace Blazix.Registry;

/// <summary>
/// Highlights code for <see cref="CodeBlockLine"/>, in C# with no JavaScript, so it works the same on the server, in
/// the browser and when prerendering. The colors are Shiki's <c>github-light</c> and <c>github-dark</c> themes.
/// </summary>
public static class CodeHighlighter
{
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ansi"] = "ansi",
        ["bash"] = "bash", ["sh"] = "bash", ["shell"] = "bash", ["shellscript"] = "bash", ["zsh"] = "bash",
        ["csharp"] = "cs", ["cs"] = "cs", ["c#"] = "cs",
        ["css"] = "css",
        ["diff"] = "diff", ["patch"] = "diff",
        ["html"] = "html", ["htm"] = "html",
        ["javascript"] = "tsx", ["js"] = "tsx", ["mjs"] = "tsx", ["cjs"] = "tsx", ["jsx"] = "tsx",
        ["json"] = "json", ["jsonc"] = "json",
        ["markdown"] = "md", ["md"] = "md",
        ["powershell"] = "ps", ["ps1"] = "ps", ["ps"] = "ps", ["pwsh"] = "ps",
        ["python"] = "py", ["py"] = "py",
        ["razor"] = "razor", ["cshtml"] = "razor", ["blazor"] = "razor",
        ["sql"] = "sql",
        ["tsx"] = "tsx",
        ["typescript"] = "ts", ["ts"] = "ts", ["mts"] = "ts", ["cts"] = "ts",
        ["xml"] = "xml", ["csproj"] = "xml", ["props"] = "xml", ["targets"] = "xml", ["xaml"] = "xml", ["svg"] = "xml",
        ["yaml"] = "yaml", ["yml"] = "yaml",
    };

    /// <summary>The languages it highlights. Aliases such as <c>ts</c>, <c>cs</c>, <c>sh</c> and <c>yml</c> work too.</summary>
    public static IReadOnlyList<string> Languages { get; } =
    [
        "ansi", "bash", "csharp", "css", "diff", "html", "javascript", "json", "jsx", "markdown", "powershell", "python",
        "razor", "sql", "tsx", "typescript", "xml", "yaml",
    ];

    /// <summary>Whether <paramref name="language"/> (a name or an alias) is highlighted, rather than shown as plain text.</summary>
    public static bool IsSupported(string? language) => Resolve(language) is not null;

    /// <summary>
    /// Highlights <paramref name="code"/>, and returns one fragment per line for <see cref="CodeBlockLine"/>. A trailing
    /// newline is ignored. A language that isn't supported comes back as plain lines. Use <see cref="HighlightedCode"/>
    /// for code that streams in.
    /// </summary>
    public static IReadOnlyList<RenderFragment> Highlight(string code, string? language) =>
        new HighlightedCode().Highlight(code, language);

    internal static string? Resolve(string? language) =>
        language is not null && Aliases.TryGetValue(language.Trim(), out var name) ? name : null;
}

/// <summary>
/// Highlights code that changes, such as code streaming in. Each call reads only the lines from the first one that
/// changed since the last call, so keep one instance per block.
/// </summary>
public sealed class HighlightedCode
{
    private sealed record Row(string Text, LexState? Start, LexState? End, RenderFragment Fragment);

    // Each hue's color in github-light and github-dark, as a style that sets Shiki's variables.
    private static readonly string[] Styles =
    [
        Style("#24292E", "#E1E4E8"),
        Style("#6A737D", "#6A737D"),
        Style("#D73A49", "#F97583"),
        Style("#032F62", "#9ECBFF"),
        Style("#005CC5", "#79B8FF"),
        Style("#6F42C1", "#B392F0"),
        Style("#22863A", "#85E89D"),
        Style("#E36209", "#FFAB70"),
        Style("#032F62", "#DBEDFF"),
        Style("#B31D28", "#FDAEB7"),
    ];

    private const string TokenClass = "text-(--shiki-light) dark:text-(--shiki-dark)";

    private readonly List<Row> _rows = [];
    private string? _language;

    /// <summary>
    /// Highlights <paramref name="code"/>, and returns one fragment per line for <see cref="CodeBlockLine"/>. A trailing
    /// newline is ignored. A language that isn't supported comes back as plain lines.
    /// </summary>
    public IReadOnlyList<RenderFragment> Highlight(string code, string? language)
    {
        ArgumentNullException.ThrowIfNull(code);
        var name = CodeHighlighter.Resolve(language);
        if (name != _language)
        {
            _rows.Clear();
            _language = name;
        }

        var text = code.Replace("\r\n", "\n");
        if (text.EndsWith('\n'))
        {
            text = text[..^1];
        }
        var lines = text.Split('\n');
        var fragments = new RenderFragment[lines.Length];
        var state = name is null or "ansi" ? null : new LexState($"{name}.root", null, null);
        for (var i = 0; i < lines.Length; i++)
        {
            if (i < _rows.Count && _rows[i].Text == lines[i] && Equals(_rows[i].Start, state))
            {
                fragments[i] = _rows[i].Fragment;
                state = _rows[i].End;
                continue;
            }

            var start = state;
            var fragment = Read(lines[i], name, ref state);
            var row = new Row(lines[i], start, state, fragment);
            if (i < _rows.Count)
            {
                _rows[i] = row;
            }
            else
            {
                _rows.Add(row);
            }
            fragments[i] = fragment;
        }
        if (_rows.Count > lines.Length)
        {
            _rows.RemoveRange(lines.Length, _rows.Count - lines.Length);
        }
        return fragments;
    }

    private static RenderFragment Read(string line, string? name, ref LexState? state)
    {
        if (line.Length == 0)
        {
            // An empty line holds a newline, as CodeBlockLine's own empty line does, so copying keeps blank lines.
            return static builder => builder.AddContent(0, "\n");
        }
        switch (name)
        {
            case null:
                return builder => builder.AddContent(0, line);
            case "ansi":
                return Render(HighlightAnsi.Line(line));
        }
        var stack = state!;
        var tokens = HighlightLexer.Line(line, ref stack);
        state = stack;
        return Render([.. tokens.Select(t => (t.Text, Styles[(int)t.Hue]))]);
    }

    /// <summary>A span per run of one color. Whitespace joins the run before it, and leading whitespace stays unstyled.</summary>
    private static RenderFragment Render(List<(string Text, string Style)> tokens)
    {
        var runs = new List<(string Text, string? Style)>();
        foreach (var (text, style) in tokens)
        {
            if (text.Length == 0)
            {
                continue;
            }
            if (runs.Count > 0 && (runs[^1].Style == style || string.IsNullOrWhiteSpace(text)))
            {
                runs[^1] = (runs[^1].Text + text, runs[^1].Style);
            }
            else
            {
                runs.Add((text, string.IsNullOrWhiteSpace(text) ? null : style));
            }
        }
        var spans = runs.ToArray();
        return builder =>
        {
            foreach (var (text, style) in spans)
            {
                if (style is null)
                {
                    builder.AddContent(0, text);
                    continue;
                }
                builder.OpenElement(1, "span");
                builder.AddAttribute(2, "style", style);
                builder.AddAttribute(3, "class", TokenClass);
                builder.AddContent(4, text);
                builder.CloseElement();
            }
        };
    }

    internal static string Style(string light, string dark) => $"--shiki-light:{light};--shiki-dark:{dark}";
}

/// <summary>
/// Terminal output: SGR escape codes become colors from the themes' terminal palettes, and other escape codes are
/// dropped. Each line starts with the default colors, as in Shiki.
/// </summary>
internal static partial class HighlightAnsi
{
    private static readonly string[] Light =
    [
        "#24292e", "#d73a49", "#28a745", "#dbab09", "#0366d6", "#5a32a3", "#1b7c83", "#6a737d",
        "#959da5", "#cb2431", "#22863a", "#b08800", "#005cc5", "#5a32a3", "#3192aa", "#d1d5da",
    ];

    private static readonly string[] Dark =
    [
        "#586069", "#ea4a5a", "#34d058", "#ffea7f", "#2188ff", "#b392f0", "#39c5cf", "#d1d5da",
        "#959da5", "#f97583", "#85e89d", "#ffea7f", "#79b8ff", "#b392f0", "#56d4dd", "#fafbfc",
    ];

    private static readonly int[] Levels = [0, 95, 135, 175, 215, 255];

    [GeneratedRegex(@"\u001b\[([\d;?]*)([A-Za-z])", RegexOptions.None, 500)]
    private static partial Regex Escape();

    public static List<(string Text, string Style)> Line(string line)
    {
        var tokens = new List<(string Text, string Style)>();
        (string Light, string Dark)? color = null;
        var dim = false;
        var position = 0;
        foreach (Match escape in Escape().Matches(line))
        {
            if (escape.Index > position)
            {
                tokens.Add((line[position..escape.Index], StyleOf(color, dim)));
            }
            position = escape.Index + escape.Length;
            if (escape.Groups[2].Value == "m")
            {
                Apply(escape.Groups[1].Value, ref color, ref dim);
            }
        }
        if (position < line.Length)
        {
            tokens.Add((line[position..], StyleOf(color, dim)));
        }
        return tokens;
    }

    private static void Apply(string parameters, ref (string Light, string Dark)? color, ref bool dim)
    {
        var codes = parameters.Length == 0
            ? [0]
            : parameters.Split(';').Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).ToArray();
        var i = 0;
        while (i < codes.Length)
        {
            switch (codes[i])
            {
                case 0:
                    color = null;
                    dim = false;
                    break;
                case 2:
                    dim = true;
                    break;
                case 22:
                    dim = false;
                    break;
                case >= 30 and <= 37:
                    color = (Light[codes[i] - 30], Dark[codes[i] - 30]);
                    break;
                case >= 90 and <= 97:
                    color = (Light[codes[i] - 82], Dark[codes[i] - 82]);
                    break;
                case 39:
                    color = null;
                    break;
                case 38 or 48 when i + 2 < codes.Length && codes[i + 1] == 5:
                    if (codes[i] == 38)
                    {
                        color = Indexed(codes[i + 2]);
                    }
                    i += 2;
                    break;
                case 38 or 48 when i + 4 < codes.Length && codes[i + 1] == 2:
                    if (codes[i] == 38)
                    {
                        var rgb = Hex(codes[i + 2], codes[i + 3], codes[i + 4]);
                        color = (rgb, rgb);
                    }
                    i += 4;
                    break;
            }
            i++;
        }
    }

    private static (string Light, string Dark) Indexed(int index)
    {
        if (index < 16)
        {
            return (Light[index], Dark[index]);
        }
        string rgb;
        if (index < 232)
        {
            var cube = index - 16;
            rgb = Hex(Levels[cube / 36 % 6], Levels[cube / 6 % 6], Levels[cube % 6]);
        }
        else
        {
            var gray = 8 + (Math.Min(index, 255) - 232) * 10;
            rgb = Hex(gray, gray, gray);
        }
        return (rgb, rgb);
    }

    private static string Hex(int r, int g, int b) =>
        string.Create(CultureInfo.InvariantCulture, $"#{Math.Clamp(r, 0, 255):x2}{Math.Clamp(g, 0, 255):x2}{Math.Clamp(b, 0, 255):x2}");

    private static string StyleOf((string Light, string Dark)? color, bool dim)
    {
        var (light, dark) = color ?? ("#24292e", "#e1e4e8");
        return dim ? HighlightedCode.Style(light + "80", dark + "80") : HighlightedCode.Style(light, dark);
    }
}
