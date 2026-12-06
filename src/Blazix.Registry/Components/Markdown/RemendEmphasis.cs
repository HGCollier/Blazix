// Ported to C# from remend, part of Streamdown (commit 825735d, after 1.5.1): https://github.com/vercel/streamdown/tree/main/packages/remend
// Copyright 2023 Vercel, Inc. Licensed under the Apache License, Version 2.0: http://www.apache.org/licenses/LICENSE-2.0

namespace Blazix.Registry;

/// <summary>
/// remend's emphasis healing: matches the delimiter runs of the last inline block as micromark does (CommonMark and
/// GFM strikethrough), then searches for the closers that leave the fewest markers literal.
/// </summary>
internal static class RemendEmphasis
{
    // More open runs than nesting plausibly reaches means the markers are literal text, like a list of globs
    private const int MaxOpenRuns = 4;

    // A longer run is a divider or filler, not emphasis an author is still typing, and searching a closer for it is
    // quadratic in its length
    private const int MaxDelimiterRun = 16;

    // How much matching one heal may do, counted in delimiter runs rematched. Real text spends a few hundred; past this
    // the markers are literal and the input comes back unchanged rather than stalling the render.
    private const int MaxHealWork = 250_000;

    // A closer's class is all a match can depend on besides the opener: its marker, whether it can open, and its length
    // modulo 3. Each class records the lowest opener a search of it has proven can't match.
    private const int OpenerClasses = 14;

    /// <summary>Which completions are on, and whether a lone $ opens math, which hides the markers in it.</summary>
    public sealed record Flags(bool Bold, bool BoldItalic, bool InlineCode, bool InlineMath, bool Italic, bool Strikethrough);

    /// <summary>Completes the unclosed emphasis at the end of <paramref name="text"/>.</summary>
    public static string HandleIncompleteEmphasis(string text, Flags flags)
    {
        if (!(flags.InlineCode && RemendScan.Get(text).OpenSpan is not null))
        {
            return HealEmphasis(text, flags);
        }

        // Emphasis closers must land after the code span closes, so close it first and keep that only when emphasis
        // needed healing too
        var closed = RemendHandlers.HandleIncompleteInlineCode(text);
        if (!string.Equals(closed, text, StringComparison.Ordinal))
        {
            var healed = HealEmphasis(closed, flags);
            return string.Equals(healed, closed, StringComparison.Ordinal) ? text : healed;
        }

        // A closer that breaks up a trailing backtick run would let the span close after it, which would swallow it
        var result = HealEmphasis(text, flags);
        return string.Equals(RemendHandlers.HandleIncompleteInlineCode(result), result, StringComparison.Ordinal) ? result : text;
    }

    private static string HealEmphasis(string text, Flags flags)
    {
        var insertAt = FindInsertionPoint(text);
        var match = MatchDelimiterRuns(text, flags.InlineMath);
        var last = match.Runs.Count > 0 ? match.Runs[^1] : null;
        var trailing = last is not null && last.Index + last.Length == insertAt ? last : null;
        var context = new HealContext(PrepareHeal(text, insertAt, flags.InlineMath), flags, PrepareGates(text, insertAt, match),
            insertAt, match.Literal, match, text, trailing);
        var budget = new HealBudget { Remaining = MaxHealWork };
        var heal = HealFrom(context, match.Open, budget, []);

        // A trailing run that closes something may instead be literal text, with the runs open before it still needing
        // closers
        if (trailing is not null && trailing.Count < trailing.Length)
        {
            heal = HealWithTrailingAsText(context, trailing, heal, budget);
        }

        // A search past the budget means the markers are literal text
        return heal is null ? text : InsertAtPoint(text, insertAt, heal.Closers);
    }

    // Reads the trailing run as literal text, and keeps that completion when it leaves fewer markers literal. Null when
    // the search runs past its budget.
    private static Heal? HealWithTrailingAsText(HealContext context, Run trailing, Heal? heal, HealBudget budget)
    {
        var prefix = MatchDelimiterRuns(context.Text[..trailing.Index], context.Flags.InlineMath);
        var asText = trailing.Clone();
        asText.Count = trailing.Length;
        var streaming = trailing.Count > 0 || trailing.ClosesPartially;
        var alternateMatch = prefix with { Runs = [.. prefix.Runs, asText] };
        var alternative = HealFrom(
            context with
            {
                Gates = PrepareGates(context.Text, context.InsertAt, alternateMatch),
                Literal = prefix.Literal + asText.Count,
                Match = alternateMatch,
                Trailing = asText,
            },
            prefix.Open, budget, streaming ? [] : [trailing.Index]);
        if (alternative is null)
        {
            return null;
        }
        // Reading the trailing run as text must not repair spans the author already closed by re-pairing their runs
        var targets = alternative.Targets.ToHashSet();
        var healed = MatchHealed(context.Base, alternative.Closers);
        var countBefore = CountsByIndex(context.Match.Runs);
        var keepsAuthoredRuns = healed.Runs.All(run =>
            run.Index >= trailing.Index || targets.Contains(run.Index)
            || (countBefore.TryGetValue(run.Index, out var count) && run.Count == count));
        return heal is not null && alternative.Literal < heal.Literal && keepsAuthoredRuns ? alternative : heal;
    }

    /// <summary>A delimiter run: a run of *, _ or ~ and how it flanks.</summary>
    private sealed class Run
    {
        /// <summary>Whether the last opener this run closed is still partly open.</summary>
        public bool ClosesPartially { get; set; }

        /// <summary>The markers still unmatched.</summary>
        public int Count { get; set; }

        /// <summary>Index of the run's first unescaped marker.</summary>
        public int Index { get; init; }

        /// <summary>The run's unescaped length before any were matched.</summary>
        public int Length { get; set; }

        public char Marker { get; init; }

        public bool CanClose { get; set; }

        public bool CanOpen { get; set; }

        public string NextChar { get; set; } = "";

        public int PairsClosed { get; set; }

        public int PairsOpened { get; set; }

        public string PrevChar { get; init; } = "";

        /// <summary>Start of the link label holding the run, or -1 outside any label.</summary>
        public int Scope { get; init; }

        public Run Clone() => (Run)MemberwiseClone();
    }

    private sealed record Pair(Run Closer, Run Opener, int Used);

    /// <summary>
    /// A block's matched runs: how many markers render as literal text, the runs still open outside link labels
    /// (innermost first), the pairs and every run.
    /// </summary>
    private sealed record Match(int Literal, IReadOnlyList<Run> Open, IReadOnlyList<Pair> Pairs, IReadOnlyList<Run> Runs);

    private sealed record Label(int End, int Start);

    /// <summary>
    /// The authored text's runs, reused to match each candidate completion. Slow when the closers would land where runs
    /// aren't collected.
    /// </summary>
    private sealed record HealBase(bool InlineMath, int InsertAt, IReadOnlyList<Run> Runs, bool Slow, string Text);

    private sealed record Gates(Dictionary<int, Run> FirstClosedBy, int LastContent, Dictionary<int, Run> PreviousRun);

    /// <summary>What a completion searches over. Trailing is the authored run the first closer would extend.</summary>
    private sealed record HealContext(HealBase Base, Flags Flags, Gates Gates, int InsertAt, int Literal, Match Match,
        string Text, Run? Trailing);

    private sealed class Heal
    {
        public string Closers { get; set; } = "";

        public int Literal { get; set; }

        public List<int> Targets { get; set; } = [];

        public Heal Copy() => new() { Closers = Closers, Literal = Literal, Targets = [.. Targets] };
    }

    private sealed class HealBudget
    {
        public int Remaining { get; set; }
    }

    private sealed class LabelCursor
    {
        public int At { get; set; }
    }

    private static bool IsMarker(string c) => c is "*" or "_" or "~";

    private static bool IsMarker(char c) => c is '*' or '_' or '~';

    // The start and end of the text count as white space for flanking
    private static bool IsWhitespaceOrEdge(string c) => c.Length == 0 || RemendText.HasJsWhitespace(c);

    private static bool IsPunctuationChar(string c) => c.Length != 0 && RemendText.HasPunctuationOrSymbol(c);

    // micromark treats every attention marker (* _ ~) as flanking punctuation, so an asterisk or underscore run beside one
    // can open or close that side
    private static bool BesideMarker(char marker, string c) => marker != '~' && IsMarker(c);

    // Flanking per CommonMark, with the stricter underscore rules: a run that flanks on both sides opens only after
    // punctuation and closes only before it, so word-internal runs (snake__case) can't open or close. Tildes follow the
    // asterisk rules, and a tilde run longer than 2 is inert.
    private static void ApplyFlanking(Run run)
    {
        var marker = run.Marker;
        var leftFlanking = BesideMarker(marker, run.NextChar) || !(IsWhitespaceOrEdge(run.NextChar)
            || (IsPunctuationChar(run.NextChar) && !IsWhitespaceOrEdge(run.PrevChar) && !IsPunctuationChar(run.PrevChar)));
        var rightFlanking = BesideMarker(marker, run.PrevChar) || !(IsWhitespaceOrEdge(run.PrevChar)
            || (IsPunctuationChar(run.PrevChar) && !IsWhitespaceOrEdge(run.NextChar) && !IsPunctuationChar(run.NextChar)));
        if (marker == '_')
        {
            run.CanClose = rightFlanking && (!leftFlanking || IsPunctuationChar(run.NextChar));
            run.CanOpen = leftFlanking && (!rightFlanking || IsPunctuationChar(run.PrevChar));
            return;
        }
        var inert = marker == '~' && run.Length > 2;
        run.CanClose = rightFlanking && !inert;
        run.CanOpen = leftFlanking && !inert;
    }

    private static Run CreateRun(char marker, int index, int length, string prevChar, string nextChar, int scope)
    {
        var run = new Run
        {
            Count = length, Index = index, Length = length, Marker = marker, NextChar = nextChar, PrevChar = prevChar,
            Scope = scope,
        };
        ApplyFlanking(run);
        return run;
    }

    private static int FindOpenInlineMath(RemendScan scan, bool inlineMath)
    {
        var text = scan.Text;
        var start = text.Length;
        while (start > 0 && scan.InMathAt(start - 1, inlineMath))
        {
            start--;
        }
        var isInlineDollar = start < text.Length && RemendText.At(text, start - 1) == '$' && text[start] != '$';
        return isInlineDollar ? start : text.Length;
    }

    // An unclosed code span or inline math renders as literal text, so its markers still count. Markers in a bare URL
    // are part of the link.
    private static bool IsProseAt(RemendScan scan, int i, int openMath, bool inlineMath) =>
        scan.RegionAt(i) is RemendScan.Prose or RemendScan.CodeSpanOpen
        && !(i < openMath && scan.InMathAt(i, inlineMath))
        && !scan.InLinkUrlAt(i)
        && !scan.InHtmlTagAt(i)
        && !scan.InAutolinkAt(i);

    // Emphasis inside a completed link's text resolves on its own, so the label walls its runs off from the rest
    private static List<Label> FindLinkLabels(RemendScan scan, int from, int openMath, bool inlineMath)
    {
        var text = scan.Text;
        var labels = new List<Label>();
        var openers = new Stack<int>();
        var inactiveThrough = -1;
        for (var i = from; i < text.Length; i++)
        {
            var c = text[i];
            if ((c != '[' && c != ']') || RemendScan.IsEscaped(text, i) || !IsProseAt(scan, i, openMath, inlineMath))
            {
                continue;
            }
            if (c == '[')
            {
                openers.Push(i);
                continue;
            }
            if (!openers.TryPop(out var opener) || opener <= inactiveThrough || RemendText.At(text, i + 1) != '('
                || !scan.InLinkUrlAt(i + 2))
            {
                continue;
            }
            labels.Add(new Label(i, opener));
            // Links can't contain links. Every opener left precedes this one, so a boundary deactivates them, and they
            // stay on the stack to consume their closing brackets.
            if (RemendText.At(text, opener - 1) != '!' || RemendScan.IsEscaped(text, opener - 1))
            {
                inactiveThrough = opener;
            }
        }
        return labels;
    }

    // Labels are nested or disjoint, so the one holding a position is the innermost that started before it and hasn't
    // ended, which a sorted sweep finds without scanning every label per run
    private static int ScopeAt(List<Label> labels, int index, LabelCursor cursor, List<Label> active)
    {
        while (cursor.At < labels.Count && labels[cursor.At].Start < index)
        {
            active.Add(labels[cursor.At]);
            cursor.At++;
        }
        var end = active.Count;
        while (end > 0 && active[end - 1].End <= index)
        {
            end--;
        }
        // An ended outer label can't sit above a live inner one, but a partial overlap would, so every ended label goes
        if (end < active.Count)
        {
            active.RemoveAll(label => label.End <= index);
        }
        return active.Count > 0 ? active[^1].Start : -1;
    }

    private static List<Run> CollectDelimiterRuns(RemendScan scan, int from, bool inlineMath)
    {
        var text = scan.Text;
        var runs = new List<Run>();
        var openMath = FindOpenInlineMath(scan, inlineMath);
        var labels = FindLinkLabels(scan, from, openMath, inlineMath)
            .OrderBy(label => label.Start)
            .ThenByDescending(label => label.End)
            .ToList();
        var cursor = new LabelCursor();
        var activeLabels = new List<Label>();
        var i = from;
        while (i < text.Length)
        {
            var marker = text[i];
            if (!(IsMarker(marker) && IsRunMarker(i, marker)))
            {
                i++;
                continue;
            }
            var end = i + 1;
            while (end < text.Length && IsRunMarker(end, marker))
            {
                end++;
            }
            // A backslash escapes the run's first marker, which stays literal punctuation before the rest
            var escaped = RemendScan.IsEscaped(text, i);
            var start = escaped ? i + 1 : i;
            if (end > start)
            {
                runs.Add(CreateRun(marker, start, end - start, escaped ? marker.ToString() : RemendText.CharBefore(text, i),
                    RemendText.CodePointAt(text, end), ScopeAt(labels, start, cursor, activeLabels)));
            }
            i = end;
        }
        return runs;

        bool IsRunMarker(int at, char marker) => text[at] == marker && IsProseAt(scan, at, openMath, inlineMath);
    }

    // The rule of 3: when either run can both open and close, they match only if their combined length isn't a multiple
    // of 3, unless both lengths are. Lengths are what's left of each run after earlier partial matches.
    private static bool ViolatesRuleOfThree(Run opener, Run closer) =>
        (closer.CanOpen || opener.CanClose)
        && (opener.Count + closer.Count) % 3 == 0
        && !(opener.Count % 3 == 0 && closer.Count % 3 == 0);

    private static bool CanMatch(Run opener, Run closer)
    {
        if (opener.Marker != closer.Marker)
        {
            return false;
        }
        return closer.Marker == '~' ? opener.Count == closer.Count : !ViolatesRuleOfThree(opener, closer);
    }

    private static int CloserClass(Run closer)
    {
        if (closer.Marker == '~')
        {
            return 12 + closer.Count - 1;
        }
        var kind = closer.Marker == '_' ? 6 : 0;
        return kind + (closer.CanOpen ? 3 : 0) + closer.Count % 3;
    }

    private static int[] OpenerBottoms(int floor) => [.. Enumerable.Repeat(floor, OpenerClasses)];

    private static (int From, int To) MarkerRange(char marker) => marker switch
    {
        '~' => (12, 14),
        '_' => (6, 12),
        _ => (0, 6),
    };

    // A match changed an opener's length, which can let a closer class that already passed it match it now
    private static void Reopen(int[] bottoms, Run opener, int index)
    {
        var (from, to) = MarkerRange(opener.Marker);
        for (var cls = from; cls < to; cls++)
        {
            if (bottoms[cls] > index)
            {
                bottoms[cls] = index;
            }
        }
    }

    private static void ClampBottoms(int[] bottoms, int length)
    {
        for (var cls = 0; cls < bottoms.Length; cls++)
        {
            if (bottoms[cls] > length)
            {
                bottoms[cls] = length;
            }
        }
    }

    private static void MatchCloser(List<Run> stack, int floor, int[] bottoms, Run closer, List<Pair> pairs)
    {
        while (closer.Count > 0)
        {
            var cls = CloserClass(closer);
            var openerIndex = stack.Count - 1;
            var limit = Math.Max(floor, bottoms[cls]);
            while (openerIndex >= limit && !CanMatch(stack[openerIndex], closer))
            {
                openerIndex--;
            }
            if (openerIndex < limit)
            {
                // Everything above failed for this class, and a later closer of it can only see more openers
                bottoms[cls] = stack.Count;
                return;
            }

            var opener = stack[openerIndex];
            var used = 1;
            if (closer.Marker == '~')
            {
                used = closer.Count;
            }
            else if (opener.Count >= 2 && closer.Count >= 2)
            {
                used = 2;
            }
            opener.Count -= used;
            closer.Count -= used;
            opener.PairsOpened++;
            closer.PairsClosed++;
            closer.ClosesPartially = opener.Count > 0;
            pairs.Add(new Pair(closer, opener, used));
            if (opener.Count > 0)
            {
                // The opener's new length can match a class that already skipped it
                Reopen(bottoms, opener, openerIndex);
                Truncate(stack, openerIndex + 1);
            }
            else
            {
                Truncate(stack, openerIndex);
            }
            ClampBottoms(bottoms, stack.Count);
        }
    }

    private static void Truncate<T>(List<T> list, int length)
    {
        if (length < list.Count)
        {
            list.RemoveRange(length, list.Count - length);
        }
    }

    // Pairs an earlier pass matched wall off the runs between them, so a run inside a pair can't match one outside it
    private static List<Run> MatchPass(List<Run> runs, Func<Run, bool> inPass, List<Pair> pairs)
    {
        var stack = new List<Run>();
        var floors = new List<int>();
        // Bounds recorded inside a label don't apply outside it, so each pair an earlier pass opened gets its own
        var bounds = new List<int[]> { OpenerBottoms(0) };

        foreach (var run in runs)
        {
            if (!inPass(run))
            {
                for (var i = 0; i < run.PairsClosed; i++)
                {
                    Truncate(stack, Pop(floors) ?? 0);
                    Pop(bounds);
                    ClampBottoms(bounds.Count > 0 ? bounds[^1] : [], stack.Count);
                }
                for (var i = 0; i < run.PairsOpened; i++)
                {
                    floors.Add(stack.Count);
                    bounds.Add(OpenerBottoms(stack.Count));
                }
                continue;
            }
            if (run.CanClose)
            {
                MatchCloser(stack, floors.Count > 0 ? floors[^1] : 0, bounds.Count > 0 ? bounds[^1] : OpenerBottoms(0), run, pairs);
            }
            if (run is { CanOpen: true, Count: > 0 })
            {
                stack.Add(run);
            }
        }
        return stack;
    }

    private static int? Pop(List<int> list)
    {
        if (list.Count == 0)
        {
            return null;
        }
        var last = list[^1];
        list.RemoveAt(list.Count - 1);
        return last;
    }

    private static void Pop(List<int[]> list)
    {
        if (list.Count > 0)
        {
            list.RemoveAt(list.Count - 1);
        }
    }

    private static bool IsTilde(Run run) => run.Marker == '~';

    private static bool IsAttention(Run run) => run.Marker != '~';

    // micromark resolves attention and strikethrough in the order each first appears in the block, link text included,
    // and an inert tilde run never reaches the strikethrough resolver
    private static Func<Run, bool>[] PassOrder(IReadOnlyList<Run> runs)
    {
        var first = runs.FirstOrDefault(run => !IsTilde(run) || run.Length <= 2);
        return first is not null && IsTilde(first) ? [IsTilde, IsAttention] : [IsAttention, IsTilde];
    }

    private static Match MatchRuns(List<Run> runs)
    {
        // Each label's runs match on their own, in the order the labels first appear
        var scopes = new List<(int Scope, List<Run> Runs)>();
        var scopeIndex = new Dictionary<int, int>();
        foreach (var run in runs)
        {
            if (scopeIndex.TryGetValue(run.Scope, out var at))
            {
                scopes[at].Runs.Add(run);
            }
            else
            {
                scopeIndex[run.Scope] = scopes.Count;
                scopes.Add((run.Scope, [run]));
            }
        }
        var pairs = new List<Pair>();
        var passes = PassOrder(runs);
        var open = new List<Run>();
        foreach (var (scope, scoped) in scopes)
        {
            var left = passes.SelectMany(inPass => MatchPass(scoped, inPass, pairs)).ToList();
            if (scope == -1)
            {
                open = left;
            }
        }
        return new Match(runs.Sum(run => run.Count), [.. open.OrderByDescending(run => run.Index)], pairs, runs);
    }

    /// <summary>Matches the runs of the text's last inline block, where <paramref name="inlineMath"/> decides if a lone $ opens math.</summary>
    private static Match MatchDelimiterRuns(string text, bool inlineMath)
    {
        var scan = RemendScan.Get(text);
        return MatchRuns(CollectDelimiterRuns(scan, RemendHandlers.FindInlineBlockStart(scan), inlineMath));
    }

    private static HealBase PrepareHeal(string text, int insertAt, bool inlineMath)
    {
        var scan = RemendScan.Get(text);
        var from = RemendHandlers.FindInlineBlockStart(scan);
        // Past a trailing blank line the closers would start a block of their own, and inside a tag, math or a fence
        // their markers aren't collected
        var slow = from > insertAt || (insertAt > 0
            && (scan.InHtmlTagAt(insertAt - 1) || scan.InMathAt(insertAt - 1, inlineMath) || scan.IsFenceAt(insertAt - 1)));
        return new HealBase(inlineMath, insertAt, CollectDelimiterRuns(scan, from, inlineMath), slow, text);
    }

    private static string InsertClosers(HealBase heal, string closers) =>
        string.Concat(heal.Text.AsSpan(0, heal.InsertAt), closers, heal.Text.AsSpan(heal.InsertAt));

    // Only the runs beside the insertion point change, so just those are rebuilt
    private static Match MatchHealed(HealBase heal, string closers)
    {
        if (heal.Slow)
        {
            return MatchDelimiterRuns(InsertClosers(heal, closers), heal.InlineMath);
        }
        var insertAt = heal.InsertAt;
        var text = heal.Text;
        var runs = heal.Runs.Select(run =>
        {
            var copy = run.Clone();
            copy.ClosesPartially = false;
            copy.Count = run.Length;
            copy.PairsClosed = 0;
            copy.PairsOpened = 0;
            return copy;
        }).ToList();
        var after = RemendText.CodePointAt(text, insertAt);
        var start = 0;
        var last = runs.Count > 0 ? runs[^1] : null;
        if (last is not null && last.Scope == -1 && last.Index + last.Length == insertAt)
        {
            while (start < closers.Length && closers[start] == last.Marker)
            {
                start++;
            }
            last.Length += start;
            last.Count = last.Length;
            last.NextChar = CharAfter(start);
            ApplyFlanking(last);
        }

        while (start < closers.Length)
        {
            var end = start + 1;
            while (end < closers.Length && closers[end] == closers[start])
            {
                end++;
            }
            runs.Add(CreateRun(closers[start], insertAt + start, end - start,
                start == 0 ? RemendText.CharBefore(text, insertAt) : closers[start - 1].ToString(), CharAfter(end), -1));
            start = end;
        }
        return MatchRuns(runs);

        string CharAfter(int i) => i < closers.Length ? closers[i].ToString() : after;
    }

    private static string KindOf(Pair pair) => pair.Opener.Marker == '~' ? "~" : $"{pair.Opener.Marker}{pair.Used}";

    // Each pair's parent is the innermost pair whose opener comes strictly before its own and whose closer isn't
    // before its own. Pairs never cross, so a sweep in opener order with a stack of enclosing pairs finds every parent.
    private static Dictionary<Pair, Pair?> ParentsOf(IReadOnlyList<Pair> pairs)
    {
        var sorted = pairs.OrderBy(pair => pair.Opener.Index).ThenByDescending(pair => pair.Closer.Index).ToList();
        var parents = new Dictionary<Pair, Pair?>(ReferenceEqualityComparer.Instance);
        var stack = new List<Pair>();
        foreach (var pair in sorted)
        {
            while (stack.Count > 0 && stack[^1].Closer.Index < pair.Closer.Index)
            {
                stack.RemoveAt(stack.Count - 1);
            }
            var top = stack.Count > 0 ? stack[^1] : null;
            // A pair sharing this opener encloses it but can't be its parent, and what encloses that pair encloses
            // this one, so they share a parent
            parents[pair] = top is not null && top.Opener.Index == pair.Opener.Index ? parents[top] : top;
            // Of pairs spanning the same runs, the first matched is the parent of what they enclose, and the stable
            // sort already pushed it
            if (top is null || top.Opener.Index != pair.Opener.Index || !ReferenceEquals(top.Closer, pair.Closer))
            {
                stack.Add(pair);
            }
        }
        return parents;
    }

    // An authored pair whose opener follows punctuation, as in **注意：**这是, is usually a closer that failed flanking,
    // so emphasis around it is intended
    private static bool OpensAfterPunctuation(Pair pair) =>
        IsPunctuationChar(pair.Opener.PrevChar)
        && !IsWhitespaceOrEdge(pair.Opener.NextChar)
        && !IsPunctuationChar(pair.Opener.NextChar);

    // Authors don't nest emphasis directly inside the same emphasis, so a completion that needs that is closing runs
    // written as literal text
    private static bool NestsSameKind(Match match, int insertAt)
    {
        var parents = ParentsOf(match.Pairs);
        return match.Pairs.Any(pair =>
            parents[pair] is { } parent
            && string.Equals(KindOf(parent), KindOf(pair), StringComparison.Ordinal)
            && (Healed(pair) || (Healed(parent) && !OpensAfterPunctuation(pair))));

        bool Healed(Pair pair) => pair.Closer.Index + pair.Closer.Length > insertAt;
    }

    // Closers on a line with nothing else would turn it into a thematic break or a fence
    private static bool LeavesLineBare(HealBase heal)
    {
        var lineStart = RemendText.LastIndexOf(heal.Text, '\n', heal.InsertAt - 1) + 1;
        var prefix = RemendScan.SkipContainerPrefix(heal.Text, lineStart, heal.InsertAt);
        var line = RemendText.Slice(heal.Text, prefix.ContentStart, heal.InsertAt);
        return !line.Any(c => !RemendText.IsJsWhitespace(c) && !IsMarker(c));
    }

    private static Dictionary<int, int> CountsByIndex(IEnumerable<Run> runs)
    {
        var counts = new Dictionary<int, int>();
        foreach (var run in runs)
        {
            counts[run.Index] = run.Count;
        }
        return counts;
    }

    // The healed text's literal marker count, or null when healing left a target opener open, left a marker it added
    // literal, changed how many markers another run leaves unmatched, nested emphasis directly inside the same
    // emphasis, or closed fewer literal markers than it added
    private static int? LiteralAfterHeal(Match before, int literalBefore, HealBase heal, string closers, HashSet<int> targets)
    {
        if (LeavesLineBare(heal))
        {
            return null;
        }
        var after = MatchHealed(heal, closers);
        if (after.Literal > literalBefore - closers.Length)
        {
            return null;
        }
        var countBefore = CountsByIndex(before.Runs);
        var matchesOnlyTargets = after.Runs.All(run =>
        {
            if (targets.Contains(run.Index) || run.Index + run.Length > heal.InsertAt)
            {
                return run.Count == 0;
            }
            return run.Count == countBefore.GetValueOrDefault(run.Index);
        });
        return matchesOnlyTargets && !NestsSameKind(after, heal.InsertAt) ? after.Literal : null;
    }

    private static bool FlagFor(Run run, Flags flags)
    {
        if (run.Marker == '~')
        {
            return flags.Strikethrough;
        }
        if (run.Count >= 3)
        {
            return flags.BoldItalic;
        }
        return run is { Count: 2, Marker: '*' } ? flags.Bold : flags.Italic;
    }

    // Closers go before trailing white space, which would stop them from closing, and before a trailing backslash,
    // which would escape them
    private static int FindInsertionPoint(string text)
    {
        var end = text.Length;
        while (end > 0 && RemendText.IsJsWhitespace(text[end - 1]))
        {
            end--;
        }
        return RemendText.At(text, end - 1) == '\\' && !RemendScan.IsEscaped(text, end - 1) ? end - 1 : end;
    }

    private static string InsertAtPoint(string text, int at, string closers) =>
        closers.Length == 0 ? text : string.Concat(text.AsSpan(0, at), closers, text.AsSpan(at));

    private static bool IsWhitespaceOrMarkerChar(char c) => RemendText.IsJsWhitespace(c) || c is '_' or '~' or '*' or '`';

    // All openers share the insertion point, so the last content character is found once
    private static Gates PrepareGates(string text, int insertAt, Match match)
    {
        var lastContent = insertAt - 1;
        while (lastContent >= 0 && IsWhitespaceOrMarkerChar(text[lastContent]))
        {
            lastContent--;
        }
        var previousRun = new Dictionary<int, Run>();
        for (var i = 1; i < match.Runs.Count; i++)
        {
            previousRun[match.Runs[i].Index] = match.Runs[i - 1];
        }
        var firstClosedBy = new Dictionary<int, Run>();
        foreach (var pair in match.Pairs)
        {
            firstClosedBy.TryAdd(pair.Closer.Index, pair.Opener);
        }
        return new Gates(firstClosedBy, lastContent, previousRun);
    }

    // An asterisk after an ASCII letter or digit opens only to continue a chain of emphasis in that word, so hello*world,
    // 2**3 and A*算法 stay literal while languages written without spaces still heal. A chain whose first pair also
    // opened inside a word, as in M*A*S*H, is literal too.
    private static bool OpensColdInWord(string text, Run run, Gates gates)
    {
        if (!(run.Marker == '*'
              && RemendText.IsAsciiLetterOrDigit(RemendText.At(text, run.Index - 1))
              && RemendText.StartsWithLetterOrNumber(RemendText.Slice(text, run.Index + run.Length, run.Index + run.Length + 2))))
        {
            return false;
        }
        if (!(gates.PreviousRun.TryGetValue(run.Index, out var previous)
              && previous.Marker == '*'
              && RemendText.Slice(text, previous.Index + previous.Length, run.Index).All(RemendText.IsAsciiLetterOrDigit)))
        {
            return true;
        }
        return gates.FirstClosedBy.TryGetValue(previous.Index, out var closed)
            && RemendText.IsAsciiLetterOrDigit(RemendText.At(text, closed.Index - 1));
    }

    // Emphasis doesn't start with closing punctuation, so the * in (+, -, *, /) is a symbol
    private static bool OpensBeforeClosingPunctuation(string text, Run run) =>
        (run.Index == 0 || RemendText.IsJsWhitespace(text[run.Index - 1]))
        && RemendText.At(text, run.Index + run.Length) is ',' or ';';

    // Writing \** usually means a literal ** with a sloppy escape, so the rest of the run only closes if the author
    // closes it
    private static bool FollowsEscapedMarker(string text, Run run) =>
        RemendText.At(text, run.Index - 1) == run.Marker && RemendScan.IsEscaped(text, run.Index - 1);

    // Authors close emphasis on the line that opens it, so an opener whose line ended open is usually code written
    // outside a fence, like char *name
    private static bool LineEnded(string text, Run run)
    {
        var newline = RemendText.IndexOf(text, '\n', run.Index + run.Length);
        if (newline == -1)
        {
            return false;
        }
        for (var i = newline; i < text.Length; i++)
        {
            if (!RemendText.IsJsWhitespace(text[i]))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsGated(string text, Run run, Gates gates) =>
        run.Index + run.Length > gates.LastContent
        // Prose uses a single tilde for "approximately"
        || run is { Marker: '~', Count: 1 }
        // Models write fill-in blanks as long underscore runs, like Name: ______
        || run is { Marker: '_', Length: >= 4 }
        || OpensColdInWord(text, run, gates)
        || OpensBeforeClosingPunctuation(text, run)
        || FollowsEscapedMarker(text, run);

    // Charges one rematch of the block, false once the budget is spent
    private static bool Spend(HealBudget budget, HealContext context)
    {
        budget.Remaining -= context.Base.Runs.Count + 1;
        return budget.Remaining >= 0;
    }

    // The candidate that leaves the fewest markers literal, or null when none closes the targets or the search runs past
    // its budget
    private static Heal? BestCandidate(HealContext context, HealBudget budget, Heal heal, List<int> targets, IEnumerable<string> candidates)
    {
        var targetSet = targets.ToHashSet();
        Heal? found = null;
        foreach (var candidate in candidates)
        {
            if (!Spend(budget, context))
            {
                return null;
            }
            var closers = heal.Closers + candidate;
            var literal = LiteralAfterHeal(context.Match, context.Literal, context.Base, closers, targetSet);
            if (literal is { } count && (found is null || count < found.Literal))
            {
                found = new Heal { Closers = closers, Literal = count, Targets = targets };
            }
        }
        return found;
    }

    // Closers for a group of open runs, innermost first, where up to `reusable` markers of the first closer come from a
    // literal run already in the text. Null when the group is too long to search: its markers are literal.
    private static List<string>? CloserCandidates(List<Run> group, int reusable)
    {
        var first = group[0];
        var own = new string(first.Marker, first.Count - reusable)
            + string.Concat(group.Skip(1).Select(run => new string(run.Marker, run.Count)));
        var uniform = group.All(run => run.Marker == first.Marker);
        if (own.Length > MaxDelimiterRun)
        {
            return null;
        }
        // Closers for openers of one marker merge into one run, which the rule of 3 may let close them all only at
        // another length
        return uniform
            ? [.. Enumerable.Range(0, own.Length + reusable + 2).Select(i => new string(first.Marker, i + 1))]
            : [.. Enumerable.Range(0, reusable + 1).Select(i => new string(first.Marker, i) + own)];
    }

    // Two open runs of one kind are literal text, like globs or _id, _rev. When only double * or _ runs are open they
    // pair off instead, since a closer that failed flanking in **Note:**text leaves an opener the author may still
    // close. Tildes stay strict because GFM matches them in a separate pass.
    private static List<Run>? WithoutDuplicates(List<Run> runs)
    {
        var byKind = runs.GroupBy(run => (run.Marker, run.Count)).ToList();
        // Closing another kind can bury one run of a pair and expose the other
        if (byKind.Count > 1 && byKind.Count < runs.Count)
        {
            return null;
        }
        var healable = new HashSet<Run>(ReferenceEqualityComparer.Instance);
        foreach (var group in byKind.Select(kind => kind.ToList()))
        {
            if (group.Count > 1 && (group[0].Count == 1 || group[0].Marker == '~'))
            {
                return null;
            }
            if (group.Count % 2 == 1)
            {
                healable.Add(group.Aggregate((last, run) => run.Index > last.Index ? run : last));
            }
        }
        return [.. runs.Where(healable.Contains)];
    }

    // A closer's flanking can depend on the closers after it, so each step tries every remaining closer at once before
    // trying it alone. Null when the search runs past its budget.
    private static Heal? ExtendHeal(HealContext context, Heal start, IReadOnlyList<Run> open, HealBudget budget)
    {
        var runs = new List<Run>();
        foreach (var run in open.Where(run => run.Length <= MaxDelimiterRun && FlagFor(run, context.Flags)))
        {
            // Dividers and disabled kinds can't heal, and need no gating work
            if (IsGated(context.Text, run, context.Gates))
            {
                continue;
            }
            runs.Add(run);
            if (runs.Count > MaxOpenRuns)
            {
                return start;
            }
        }
        // Openers on ended lines still count as duplicates, which mark the markers on later lines literal too
        var healable = WithoutDuplicates(runs)?.Where(run => !LineEnded(context.Text, run)).ToList();
        if (healable is null)
        {
            return start;
        }

        // Largest subsets first, so a tie keeps the completion that closes more runs
        var subsets = new List<List<Run>> { new() };
        foreach (var run in healable)
        {
            subsets.AddRange([.. subsets.Select(set => (List<Run>)[.. set, run])]);
        }
        subsets.Reverse();
        var best = start;
        foreach (var subset in subsets.Where(subset => subset.Count > 0))
        {
            var heal = CloseAll(context, start, subset, budget);
            if (heal is null)
            {
                return null;
            }
            if (heal.Literal < best.Literal)
            {
                best = heal;
            }
        }
        return best;
    }

    // Closing one run can strand another behind the rule of 3 or nest it in the same emphasis, so the greedy pass runs
    // over every subset. Null when the search runs past its budget.
    private static Heal? CloseAll(HealContext context, Heal start, List<Run> chosen, HealBudget budget)
    {
        var heal = start.Copy();
        for (var i = 0; i < chosen.Count; i++)
        {
            if (i < chosen.Count - 1)
            {
                var closed = TryGroup(context, heal, chosen.GetRange(i, chosen.Count - i), budget);
                if (closed is null)
                {
                    return null;
                }
                if (closed.Value)
                {
                    break;
                }
            }
            if (TryGroup(context, heal, [chosen[i]], budget) is null)
            {
                return null;
            }
        }
        return heal;
    }

    // Null when the search runs past its budget; false when nothing closed
    private static bool? TryGroup(HealContext context, Heal heal, List<Run> group, HealBudget budget)
    {
        var first = group[0];
        var targets = heal.Targets.Concat(group.Select(run => run.Index)).ToList();
        // A literal run the first closer would extend already supplies markers
        var reusable = heal.Closers.Length == 0 && context.Trailing?.Marker == first.Marker
            ? Math.Min(context.Trailing.Count, first.Count - 1)
            : 0;
        if (CloserCandidates(group, reusable) is not { } candidates)
        {
            return false;
        }
        var found = BestCandidate(context, budget, heal, targets, candidates);
        if (found is null)
        {
            return budget.Remaining < 0 ? null : false;
        }
        heal.Closers = found.Closers;
        heal.Literal = found.Literal;
        heal.Targets = found.Targets;
        return true;
    }

    // Closers can change how authored runs flank and leave one open, so healing repeats until a round adds nothing.
    // Null when the search runs past its budget.
    private static Heal? HealFrom(HealContext context, IReadOnlyList<Run> open, HealBudget budget, List<int> targets)
    {
        var heal = ExtendHeal(context, new Heal { Closers = "", Literal = context.Literal, Targets = targets }, open, budget);
        while (heal is not null && heal.Closers.Length > 0)
        {
            if (!Spend(budget, context))
            {
                return null;
            }
            var reopened = MatchHealed(context.Base, heal.Closers).Open.Where(run => run.Index < context.InsertAt).ToList();
            var next = ExtendHeal(context, heal, reopened, budget);
            if (next is null || string.Equals(next.Closers, heal.Closers, StringComparison.Ordinal))
            {
                heal = next;
                break;
            }
            heal = next;
        }
        return heal;
    }
}
