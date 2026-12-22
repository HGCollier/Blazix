namespace Blazix.Registry;

/// <summary>
/// The languages' lexer states, named <c>language.state</c>. Each language starts in <c>root</c>. The rules color what
/// Shiki's TextMate grammars color under the <c>github-light</c> and <c>github-dark</c> themes, closely but not exactly.
/// </summary>
internal static partial class HighlightGrammars
{
    // Built on first use, after every file's static fields (the keyword lists) are set.
    private static readonly Lazy<Dictionary<string, StateDefinition>> Built = new(Build);

    public static Dictionary<string, StateDefinition> States => Built.Value;

    private static Dictionary<string, StateDefinition> Build()
    {
        var states = new Dictionary<string, StateDefinition>();
        AddScript(states, "ts", jsx: false);
        AddScript(states, "tsx", jsx: true);
        AddCss(states);
        AddHtml(states);
        AddXml(states);
        AddMarkdown(states);
        AddCSharp(states);
        AddRazor(states);
        AddPowerShell(states);
        AddJson(states);
        AddYaml(states);
        AddSql(states);
        AddBash(states);
        AddPython(states);
        AddDiff(states);
        return states;
    }

    private static Rule R(string pattern, Hue hue, Next next = default) => new(pattern, [hue], next);

    private static Rule R(string pattern, Hue[] hues, Next next = default) => new(pattern, hues, next);

    private static StateDefinition State(Hue fallback, params object[] rules) => new(fallback, rules);

    /// <summary>A state that can't span lines, such as a string that a line break ends.</summary>
    private static StateDefinition LineState(Hue fallback, params object[] rules) => new(fallback, rules, EndsWithLine: true);

    private static int Indent(string line) => line.Length - line.TrimStart().Length;

    private static string Words(params string[] words) => $@"\b(?:{string.Join('|', words)})\b";

    private static Func<string[], string, string?> Group(int group) => (groups, _) => groups[group];
}
