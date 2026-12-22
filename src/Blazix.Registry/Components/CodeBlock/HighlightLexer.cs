using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Blazix.Registry;

/// <summary>
/// A token's color: each one is a group of TextMate scopes that Shiki's <c>github-light</c> and <c>github-dark</c> themes
/// color alike.
/// </summary>
internal enum Hue
{
    /// <summary>The default foreground: punctuation, plain identifiers and text.</summary>
    Plain,

    Comment,

    /// <summary>Keywords, storage and operators.</summary>
    Keyword,

    /// <summary>Strings and quoted values.</summary>
    Quoted,

    /// <summary>Numbers, language constants, support names, property names and escapes.</summary>
    Constant,

    /// <summary>Functions, types and attribute names.</summary>
    Entity,

    /// <summary>Tag names, quotes and inserted lines.</summary>
    Tag,

    /// <summary>Parameters, properties and list markers.</summary>
    Variable,

    /// <summary>The body of a regular expression.</summary>
    Pattern,

    /// <summary>Deleted lines.</summary>
    Deleted,
}

/// <summary>Where the lexer goes after a rule matches: it pops <paramref name="Pops"/> states, then pushes <paramref name="Push"/>.</summary>
/// <param name="Pops">How many states to leave.</param>
/// <param name="Push">The state to enter, by name: <c>state</c> in the same language, or <c>language.state</c>.</param>
/// <param name="Param">
/// A value the pushed state keeps, such as the fence that closes it, from the rule's match and groups (the match is first)
/// and the line.
/// </param>
/// <param name="Choose">Picks the state to enter from the rule's match and groups, in place of <paramref name="Push"/>.</param>
internal readonly record struct Next(
    int Pops,
    string? Push,
    Func<string[], string, string?>? Param = null,
    Func<string[], string, string>? Choose = null)
{
    public static readonly Next Pop = new(1, null);

    public static readonly Next PopTwo = new(2, null);

    public static Next To(string state, Func<string[], string, string?>? param = null) => new(0, state, param);

    public static Next To(Func<string[], string, string> choose, Func<string[], string, string?>? param = null) =>
        new(0, null, param, choose);

    /// <summary>Leaves this state for <paramref name="state"/>.</summary>
    public static Next Then(string state) => new(1, state);
}

/// <summary>What a state does at the start of a line, before the line is read.</summary>
internal enum LineStart
{
    Stay,

    /// <summary>Leave the state, and read the line in the state below.</summary>
    PopBefore,

    /// <summary>The line closes the state: color all of it with the state's fallback, then leave.</summary>
    PopAfter,
}

/// <summary>A regular expression, the hue of its match (or one per capture group) and where the lexer goes next.</summary>
internal sealed record Rule(string Pattern, Hue[] Hues, Next Next);

/// <summary>
/// A lexer state: rules tried in order at the leftmost position any of them matches, and the hue of the text between
/// matches.
/// </summary>
/// <param name="Fallback">The hue of text no rule matches.</param>
/// <param name="Rules">Each one a <see cref="Rule"/>, or a string naming a state whose rules go in at that point.</param>
/// <param name="EndsWithLine">The state can't span lines: it's left when a line ends.</param>
/// <param name="AtLineStart">Checks each new line against the state's parameter.</param>
internal sealed record StateDefinition(
    Hue Fallback,
    object[] Rules,
    bool EndsWithLine = false,
    Func<string, string?, LineStart>? AtLineStart = null);

/// <summary>One frame of the lexer's stack. Equal stacks read the next line the same way.</summary>
internal sealed record LexState(string Name, string? Param, LexState? Parent);

/// <summary>
/// A small TextMate-like lexer. Each language is a set of named states; a state's rules join into one regular
/// expression, so each step is one match. The stack carries from one line to the next, so streamed code is read again
/// only from the first line that changed.
/// </summary>
internal static class HighlightLexer
{
    private sealed record CompiledRule(int Group, int FirstGroup, int GroupCount, Hue[] Hues, Next Next, string Language);

    private sealed record CompiledState(StateDefinition Definition, Regex? Regex, CompiledRule[] Rules);

    private static readonly ConcurrentDictionary<string, CompiledState> Compiled = new();

    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(500);

    /// <summary>The tokens of one line, and the stack the next line starts with.</summary>
    public static List<(string Text, Hue Hue)> Line(string line, ref LexState stack)
    {
        var tokens = new List<(string Text, Hue Hue)>();
        // A state that a line closes, such as a fence, closes the states inside it too.
        for (var frame = stack; frame.Parent is not null;)
        {
            var definition = Get(frame.Name).Definition;
            var start = definition.AtLineStart?.Invoke(line, frame.Param) ?? LineStart.Stay;
            if (start == LineStart.Stay)
            {
                frame = frame.Parent;
                continue;
            }
            stack = frame.Parent;
            if (start == LineStart.PopAfter)
            {
                tokens.Add((line, definition.Fallback));
                return tokens;
            }
            frame = stack;
        }

        var position = 0;
        var stalls = 0;
        while (position < line.Length)
        {
            var state = Get(stack.Name);
            var match = Match(state, line, position);
            if (match is null)
            {
                tokens.Add((line[position..], state.Definition.Fallback));
                break;
            }
            if (match.Index > position)
            {
                tokens.Add((line[position..match.Index], state.Definition.Fallback));
            }
            var rule = state.Rules.First(r => match.Groups[r.Group].Success);
            Emit(tokens, match, rule, state.Definition.Fallback);
            stack = Apply(stack, rule, match, line);
            var end = match.Index + match.Length;
            if (end > position)
            {
                position = end;
                stalls = 0;
            }
            else if (++stalls > 8)
            {
                // Rules that match nothing keep moving between states: step past a character.
                tokens.Add((line[position].ToString(), state.Definition.Fallback));
                position++;
                stalls = 0;
            }
        }

        while (stack.Parent is not null && Get(stack.Name).Definition.EndsWithLine)
        {
            stack = stack.Parent;
        }
        return tokens;
    }

    private static Match? Match(CompiledState state, string line, int position)
    {
        if (state.Regex is null)
        {
            return null;
        }
        try
        {
            var match = state.Regex.Match(line, position);
            return match.Success ? match : null;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    private static void Emit(List<(string Text, Hue Hue)> tokens, Match match, CompiledRule rule, Hue fallback)
    {
        if (match.Length == 0)
        {
            return;
        }
        if (rule.Hues.Length == 1)
        {
            tokens.Add((match.Value, rule.Hues[0]));
            return;
        }
        var position = match.Index;
        for (var i = 0; i < rule.GroupCount && i < rule.Hues.Length; i++)
        {
            var group = match.Groups[rule.FirstGroup + i];
            if (!group.Success || group.Length == 0 || group.Index < position)
            {
                continue;
            }
            if (group.Index > position)
            {
                tokens.Add((match.Value[(position - match.Index)..(group.Index - match.Index)], fallback));
            }
            tokens.Add((group.Value, rule.Hues[i]));
            position = group.Index + group.Length;
        }
        var end = match.Index + match.Length;
        if (end > position)
        {
            tokens.Add((match.Value[(position - match.Index)..], fallback));
        }
    }

    private static LexState Apply(LexState stack, CompiledRule rule, Match match, string line)
    {
        for (var i = 0; i < rule.Next.Pops && stack.Parent is not null; i++)
        {
            stack = stack.Parent;
        }
        var groups = rule.Next.Choose is null && rule.Next.Param is null ? [] : Groups(match, rule);
        if ((rule.Next.Choose?.Invoke(groups, line) ?? rule.Next.Push) is { } push)
        {
            stack = new LexState(Qualify(push, rule.Language), rule.Next.Param?.Invoke(groups, line), stack);
        }
        return stack;
    }

    private static string[] Groups(Match match, CompiledRule rule)
    {
        var groups = new string[rule.GroupCount + 1];
        groups[0] = match.Value;
        for (var i = 0; i < rule.GroupCount; i++)
        {
            groups[i + 1] = match.Groups[rule.FirstGroup + i].Value;
        }
        return groups;
    }

    private static string Qualify(string name, string language) => name.Contains('.') ? name : $"{language}.{name}";

    private static CompiledState Get(string name) => Compiled.GetOrAdd(name, Compile);

    private static CompiledState Compile(string name)
    {
        var definition = HighlightGrammars.States[name];
        var language = name[..name.IndexOf('.')];
        var rules = new List<(Rule Rule, string Language)>();
        Flatten(definition, language, rules, []);

        var pattern = new System.Text.StringBuilder();
        var counts = new int[rules.Count];
        for (var i = 0; i < rules.Count; i++)
        {
            if (i > 0)
            {
                pattern.Append('|');
            }
            pattern.Append("(?<r").Append(i).Append('>').Append(rules[i].Rule.Pattern).Append(')');
            counts[i] = CountGroups(rules[i].Rule.Pattern);
        }
        if (rules.Count == 0)
        {
            return new CompiledState(definition, null, []);
        }

        var regex = new Regex(pattern.ToString(), RegexOptions.CultureInvariant, Timeout);
        var compiled = new CompiledRule[rules.Count];
        var first = 1;
        for (var i = 0; i < rules.Count; i++)
        {
            var (rule, owner) = rules[i];
            compiled[i] = new CompiledRule(regex.GroupNumberFromName($"r{i}"), first, counts[i], rule.Hues, rule.Next, owner);
            first += counts[i];
        }
        return new CompiledState(definition, regex, compiled);
    }

    private static void Flatten(StateDefinition definition, string language, List<(Rule, string)> rules, HashSet<string> seen)
    {
        foreach (var item in definition.Rules)
        {
            switch (item)
            {
                case Rule rule:
                    rules.Add((rule, language));
                    break;
                case string include:
                    var name = Qualify(include, language);
                    if (seen.Add(name))
                    {
                        Flatten(HighlightGrammars.States[name], name[..name.IndexOf('.')], rules, seen);
                    }
                    break;
            }
        }
    }

    /// <summary>Counts a pattern's numbered groups: each opening parenthesis that isn't escaped, in a class, or followed by <c>?</c>.</summary>
    private static int CountGroups(string pattern)
    {
        var count = 0;
        // Where the class the pattern is in starts, or -1 outside one.
        var classStart = -1;
        var escaped = false;
        for (var i = 0; i < pattern.Length; i++)
        {
            if (escaped)
            {
                escaped = false;
                continue;
            }
            switch (pattern[i])
            {
                case '\\':
                    escaped = true;
                    break;
                case '[' when classStart < 0:
                    classStart = i;
                    break;
                // A ']' first in a class, or right after its '^', is a literal.
                case ']' when classStart >= 0 && i > classStart + 1 && !(i == classStart + 2 && pattern[i - 1] == '^'):
                    classStart = -1;
                    break;
                case '(' when classStart < 0 && (i + 1 >= pattern.Length || pattern[i + 1] != '?'):
                    count++;
                    break;
            }
        }
        return count;
    }
}
