// Ported to C# from remend, part of Streamdown (commit 825735d, after 1.5.1): https://github.com/vercel/streamdown/tree/main/packages/remend
// Copyright 2023 Vercel, Inc. Licensed under the Apache License, Version 2.0: http://www.apache.org/licenses/LICENSE-2.0

namespace Blazix.Registry;

/// <summary>
/// remend's link and image handler: a link or image whose URL is still streaming gets a placeholder URL, so its raw
/// syntax doesn't flash on screen.
/// </summary>
internal static class RemendLinks
{
    /// <summary>The placeholder URL of an incomplete link. remend's own, kept so the port heals as it does.</summary>
    public const string IncompleteLink = "streamdown:incomplete-link";

    /// <summary>The placeholder source of an incomplete image.</summary>
    public const string IncompleteImage = "streamdown:incomplete-image";

    // Real URLs stay far below this. Past it, the next right parenthesis ends the link, which keeps every scan bounded.
    private const int MaxDestinationScan = 2048;

    // A pass rescans the shortened text, so thousands of nested incomplete constructs would turn healing quadratic
    // without a bound. Real nesting is single digits.
    private const int MaxHealPasses = 32;

    // Scan results that aren't positions: ran out of text (the link may still be streaming), and not a destination
    private const int Open = -1;
    private const int Invalid = -2;

    /// <summary>Completes the incomplete link or image at the end of the text.</summary>
    public static string HandleIncompleteLinksAndImages(string text, RemendLinkMode linkMode, bool closeInlineCode)
    {
        var healed = HealLinksAndImages(text, linkMode);
        if (!string.Equals(healed, text, StringComparison.Ordinal) || !closeInlineCode || EndsWithPlaceholder(text))
        {
            return healed;
        }
        if (RemendScan.Get(text).OpenSpan is not { } span || RemendText.LastIndexOf(text, '[', span.Start) == -1)
        {
            return text;
        }

        // Code spans bind tighter than links, so closing an open span can swallow brackets and leave a link opener
        // unclosed. Heal against the span the inline code handler will close, and keep that only when a link needed it.
        // Trailing white space stays outside the closers, as the inline code handler leaves it.
        var body = RemendText.JsTrimEnd(text);
        var closed = RemendHandlers.HandleIncompleteInlineCode(body);
        if (string.Equals(closed, body, StringComparison.Ordinal))
        {
            return text;
        }
        var relinked = HealLinksAndImages(closed, linkMode);
        return string.Equals(relinked, closed, StringComparison.Ordinal) ? text : relinked + text[body.Length..];
    }

    /// <summary>Whether the text ends with a placeholder: a link or image this handler completed.</summary>
    public static bool EndsWithPlaceholder(string text) =>
        text.EndsWith($"]({IncompleteLink})", StringComparison.Ordinal)
        || text.EndsWith($"]({IncompleteImage})", StringComparison.Ordinal);

    /// <summary>
    /// Where the link whose "(" is at <paramref name="open"/> ends, by CommonMark's inline link rules: the destination
    /// may hold balanced or escaped parentheses, or anything inside &lt;...&gt;, and a title may sit before the ")".
    /// -1 when no ")" closes it in the scanned region.
    /// </summary>
    private static int FindLinkClose(string text, int open)
    {
        var limit = Math.Min(text.Length, open + 1 + MaxDestinationScan);
        var i = SkipSpaces(text, open + 1, limit);
        if (RemendText.At(text, i) == '<')
        {
            var next = ScanAngleDestination(text, i, limit);
            if (next < 0)
            {
                return Settle(next);
            }
            i = next;
        }
        else
        {
            var (end, closes) = ScanBareDestination(text, i, limit);
            if (closes)
            {
                return end;
            }
            i = end;
        }

        i = SkipSpaces(text, i, limit);
        if (i >= limit)
        {
            return Settle(Open);
        }
        if (text[i] == ')')
        {
            return i;
        }
        var afterTitle = ScanTitle(text, i, limit);
        if (afterTitle < 0)
        {
            return Settle(afterTitle);
        }
        i = SkipSpaces(text, afterTitle, limit);
        if (i >= limit)
        {
            return Settle(Open);
        }
        return text[i] == ')' ? i : Settle(Invalid);

        // What the scan can't settle (a destination that isn't valid, or one cut short by the cap) falls back to the
        // first ")". Running out of text is the only case that means the link may still be streaming.
        int Settle(int result) => result == Open && limit == text.Length ? -1 : RemendText.IndexOf(text, ')', open + 1);
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\r';

    // White space between the parts of an inline link
    private static int SkipSpaces(string text, int i, int limit)
    {
        var j = i;
        while (j < limit && IsSpace(text[j]))
        {
            j++;
        }
        return j;
    }

    // Just past a <...> destination starting at i, or Open or Invalid
    private static int ScanAngleDestination(string text, int i, int limit)
    {
        var j = i + 1;
        while (j < limit && text[j] != '>')
        {
            if (text[j] is '\n' or '<')
            {
                return Invalid;
            }
            j += text[j] == '\\' ? 2 : 1;
        }
        return j < limit ? j + 1 : Open;
    }

    // A destination without <...>, where parentheses must balance or be escaped. `Closes` when an unmatched ")" ends
    // the link right there.
    private static (int End, bool Closes) ScanBareDestination(string text, int i, int limit)
    {
        var depth = 0;
        var j = i;
        while (j < limit && !IsSpace(text[j]))
        {
            switch (text[j])
            {
                // A backslash escapes the character after it
                case '\\':
                    j++;
                    break;
                case '(':
                    depth++;
                    break;
                case ')' when depth == 0:
                    return (j, true);
                case ')':
                    depth--;
                    break;
            }
            j++;
        }
        return (j, false);
    }

    // Just past a "...", '...' or (...) title starting at i, or Open or Invalid
    private static int ScanTitle(string text, int i, int limit)
    {
        var closer = RemendText.At(text, i) switch
        {
            '"' => '"',
            '\'' => '\'',
            '(' => ')',
            _ => '\0',
        };
        if (closer == '\0')
        {
            return Invalid;
        }
        var j = i + 1;
        while (j < limit && text[j] != closer)
        {
            j += text[j] == '\\' ? 2 : 1;
        }
        return j < limit ? j + 1 : Open;
    }

    // An incomplete URL, like [text](partial-url
    private static string? HandleIncompleteUrl(string text, int lastParenIndex, RemendLinkMode linkMode, int blockStart)
    {
        if (FindLinkClose(text, lastParenIndex + 1) != -1)
        {
            return null;
        }
        var openBracketIndex = FindMatchingOpeningBracket(text, lastParenIndex);
        // The link text must start in the same block as its "]("
        if (openBracketIndex < blockStart || RemendScan.Get(text).IsCodeAt(openBracketIndex))
        {
            return null;
        }

        var isImage = openBracketIndex > 0 && text[openBracketIndex - 1] == '!';
        var startIndex = isImage ? openBracketIndex - 1 : openBracketIndex;
        var beforeLink = text[..startIndex];
        var altOrLinkText = text[(openBracketIndex + 1)..lastParenIndex];
        if (isImage)
        {
            return $"{beforeLink}![{altOrLinkText}]({IncompleteImage})";
        }
        return linkMode == RemendLinkMode.TextOnly
            ? beforeLink + altOrLinkText
            : $"{beforeLink}[{altOrLinkText}]({IncompleteLink})";
    }

    // The matching "[" for the "]" at closeIndex, searching back. Code spans bind tighter than links, so brackets in a
    // complete span don't count.
    private static int FindMatchingOpeningBracket(string text, int closeIndex)
    {
        var scan = RemendScan.Get(text);
        var depth = 1;
        for (var i = closeIndex - 1; i >= 0; i--)
        {
            if (scan.IsCompleteSpanAt(i))
            {
                continue;
            }
            switch (text[i])
            {
                case ']':
                    depth++;
                    break;
                case '[':
                    depth--;
                    if (depth == 0)
                    {
                        return i;
                    }
                    break;
            }
        }
        return -1;
    }

    /// <summary>The bracket structure of one text, from one pass, so the probes below are O(1).</summary>
    /// <param name="CloseOf">The matching "]" of each "[" outside complete code spans, or -1.</param>
    /// <param name="LastClose">The last "]" anywhere, or -1.</param>
    /// <param name="LastParen">The last ")" anywhere, or -1.</param>
    private sealed record BracketIndex(int[] CloseOf, int LastClose, int LastParen);

    private static BracketIndex IndexBrackets(string text, RemendScan scan)
    {
        var closeOf = new int[text.Length];
        Array.Fill(closeOf, -1);
        var open = new Stack<int>();
        for (var i = 0; i < text.Length; i++)
        {
            if (scan.IsCompleteSpanAt(i))
            {
                continue;
            }
            switch (text[i])
            {
                case '[':
                    open.Push(i);
                    break;
                case ']' when open.Count > 0:
                    closeOf[open.Pop()] = i;
                    break;
            }
        }
        return new BracketIndex(closeOf, text.LastIndexOf(']'), text.LastIndexOf(')'));
    }

    // The first incomplete "[" before maxPos, for text-only mode. The "[" at maxPos is incomplete, so it's the fallback.
    private static int FindFirstIncompleteBracket(string text, int maxPos, int blockStart, BracketIndex brackets)
    {
        var scan = RemendScan.Get(text);
        var j = blockStart;
        while (j < maxPos)
        {
            // An image's "[" isn't a link's
            if (text[j] == '[' && !scan.IsCodeAt(j) && !(j > 0 && text[j - 1] == '!'))
            {
                var closingIdx = brackets.CloseOf[j];
                if (closingIdx == -1)
                {
                    return j;
                }
                // A complete "[" that's a full link is skipped past. Only search for ")" when one exists: each search
                // is bounded and ends at the link's own ")".
                if (closingIdx + 1 < text.Length && text[closingIdx + 1] == '(' && brackets.LastParen >= closingIdx + 2
                    && FindLinkClose(text, closingIdx + 1) is var linkClose and not -1)
                {
                    j = linkClose;
                }
            }
            j++;
        }
        return maxPos;
    }

    // Unclosed link text, like [partial-text
    private static string? HandleIncompleteText(string text, int i, RemendLinkMode linkMode, int blockStart, BracketIndex brackets)
    {
        var isImage = i > 0 && text[i - 1] == '!';
        var openIndex = isImage ? i - 1 : i;
        // No "]" after it, or none that matches it
        if (brackets.LastClose > i && brackets.CloseOf[i] != -1)
        {
            return null;
        }
        if (isImage)
        {
            return $"{text[..openIndex]}![{text[(i + 1)..]}]({IncompleteImage})";
        }
        if (linkMode != RemendLinkMode.TextOnly)
        {
            return $"{text}]({IncompleteLink})";
        }
        // Strip just the first incomplete "["
        var firstIncomplete = FindFirstIncompleteBracket(text, i, blockStart, brackets);
        return string.Concat(text.AsSpan(0, firstIncomplete), text.AsSpan(firstIncomplete + 1));
    }

    private static bool OpensCompleteLink(string text, int open, BracketIndex brackets)
    {
        var close = brackets.CloseOf[open];
        // Ask only when a ")" follows "](", so "no closing ) in the scanned region" can't read as "still streaming"
        return close != -1
            && RemendText.At(text, close + 1) == '('
            && brackets.LastParen >= close + 2
            && FindLinkClose(text, close + 1) != -1;
    }

    // One healing step over the trailing incomplete link or image, if there's one
    private static string HealTrailingLinkOrImage(string text, RemendLinkMode linkMode)
    {
        // Link text can't cross blocks, so brackets before the last inline block are literal. Healing them would append
        // a closer to the wrong block, or drop every block after them.
        var scan = RemendScan.Get(text);
        var blockStart = RemendHandlers.FindInlineBlockStart(scan);

        var lastParenIndex = text.LastIndexOf("](", StringComparison.Ordinal);
        if (lastParenIndex >= blockStart && !scan.IsCodeAt(lastParenIndex)
            && HandleIncompleteUrl(text, lastParenIndex, linkMode, blockStart) is { } completed)
        {
            return completed;
        }

        // Then incomplete link text: an opening bracket with no matching closing one, searching back
        var brackets = IndexBrackets(text, scan);
        var enclosesLink = false;
        for (var i = text.LastIndexOf('['); i >= blockStart; i = i == 0 ? -1 : text.LastIndexOf('[', i - 1))
        {
            // An unclosed backtick renders as text, so a link after one still counts
            var isLink = !((i > 0 && text[i - 1] == '!') || scan.IsFenceAt(i) || scan.IsCompleteSpanAt(i));
            // Links can't contain links, so a link bracket before one is literal text. Its completed-link probe is
            // skipped too: unmatched prefixes would otherwise each rescan the rest, making this loop quadratic.
            if (isLink && enclosesLink)
            {
                continue;
            }
            var closesHere = isLink && OpensCompleteLink(text, i, brackets);
            enclosesLink |= closesHere;
            if (!(closesHere || scan.IsCodeAt(i)) && HandleIncompleteText(text, i, linkMode, blockStart, brackets) is { } result)
            {
                return result;
            }
        }
        return text;
    }

    // Removing an incomplete image can expose another construct that ended just before it, and completing one can leave
    // the link around it open, so healing repeats until the text heals to itself
    private static string HealLinksAndImages(string text, RemendLinkMode linkMode)
    {
        var current = text;
        for (var pass = 0; pass < MaxHealPasses; pass++)
        {
            var next = HealTrailingLinkOrImage(current, linkMode);
            if (string.Equals(next, current, StringComparison.Ordinal))
            {
                return next;
            }
            current = next;
        }
        return current;
    }
}
