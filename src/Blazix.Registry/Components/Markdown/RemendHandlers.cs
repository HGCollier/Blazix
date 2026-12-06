// Ported to C# from remend, part of Streamdown (commit 825735d, after 1.5.1): https://github.com/vercel/streamdown/tree/main/packages/remend
// Copyright 2023 Vercel, Inc. Licensed under the Apache License, Version 2.0: http://www.apache.org/licenses/LICENSE-2.0

using System.Text;
using System.Text.RegularExpressions;

namespace Blazix.Registry;

/// <summary>remend's smaller handlers: inline code, math, HTML tags, setext headings, tildes and comparison operators.</summary>
internal static partial class RemendHandlers
{
    private enum Paragraph
    {
        None,
        Top,
        Contained,
    }

    /// <summary>
    /// Where the text's last inline block starts: emphasis never pairs across paragraphs, list items, headings, table
    /// rows or code blocks.
    /// </summary>
    public static int FindInlineBlockStart(RemendScan scan)
    {
        var text = scan.Text;
        var start = 0;
        var quoteDepth = 0;
        var endsBlock = false;
        var paragraph = Paragraph.None;

        var lineStart = 0;
        while (lineStart <= text.Length)
        {
            var lineEnd = text.IndexOf('\n', lineStart);
            if (lineEnd == -1)
            {
                lineEnd = text.Length;
            }
            var next = lineEnd + 1;
            var prefix = RemendScan.SkipContainerPrefix(text, lineStart, lineEnd);
            var content = RemendText.JsTrim(RemendText.Slice(text, prefix.ContentStart, lineEnd));

            // The unterminated last line is where the paragraph keeps streaming
            if (lineEnd == text.Length && content.Length == 0)
            {
                break;
            }
            if (content.Length == 0
                || scan.IsFenceAt(prefix.ContentStart)
                // A list marker walk would read the first star of * * * as an item
                || IsThematicBreak(RemendText.JsTrim(RemendText.Slice(text, lineStart, lineEnd)))
                || IsThematicBreak(content)
                || (IsSetextUnderline(content) && !endsBlock)
                || (lineEnd < text.Length && StartsEmptyItem(content, paragraph, prefix, lineStart)))
            {
                start = next;
                endsBlock = false;
                paragraph = Paragraph.None;
            }
            else if (endsBlock
                     || prefix.ListIndent > 0
                     || prefix.QuoteDepth > quoteDepth
                     || IsDashPlaceholder(content)
                     || IsHeading(content)
                     || content.StartsWith('|'))
            {
                start = prefix.ContentStart;
                endsBlock = IsHeading(content) || content.StartsWith('|');
                paragraph = endsBlock ? Paragraph.None : ParagraphIn(prefix);
            }
            else if (paragraph == Paragraph.None)
            {
                paragraph = ParagraphIn(prefix);
            }
            quoteDepth = prefix.QuoteDepth;
            lineStart = next;
        }
        return Math.Min(start, text.Length);
    }

    /// <summary>
    /// Completes an unclosed inline code span. A span opened by N backticks closes only on a run of exactly N, so this
    /// appends what's left of the closing run.
    /// </summary>
    public static string HandleIncompleteInlineCode(string text)
    {
        var scan = RemendScan.Get(text);
        // Inside an unterminated fence, backticks are content, and the block streams as code
        if (scan.OpenFence is not null)
        {
            return text;
        }
        // A span can't cross into another block, so an opener before the last one stays a literal backtick
        if (scan.OpenSpan is not { } span || span.Start < FindInlineBlockStart(scan))
        {
            return text;
        }

        // The closing run goes before trailing white space: after a trailing newline it would start a line, and could
        // open a fence
        var end = text.Length;
        while (end > 0 && RemendText.IsJsWhitespace(text[end - 1]))
        {
            end--;
        }

        // No closer without content after the opening run
        var content = RemendText.Slice(text, span.Start + span.RunLength, end);
        if (content.Length == 0 || IsWhitespaceOrMarkers(content))
        {
            return text;
        }

        // A trailing backtick run is the closing run streaming
        var trailingRun = 0;
        var i = end - 1;
        while (i >= 0 && text[i] == '`')
        {
            trailingRun++;
            i--;
        }
        // A trailing run at least as long as the opener is a literal run inside the span: more backticks would only
        // extend it
        if (trailingRun >= span.RunLength)
        {
            return text;
        }

        // Completing a run that starts its line with three or more backticks would open a fence, so a full closer goes
        // after a space instead
        var runStart = end - trailingRun;
        var lineStart = RemendText.LastIndexOf(text, '\n', runStart - 1) + 1;
        var opensFence = trailingRun > 0 && span.RunLength >= 3
            && RemendText.JsTrim(RemendText.Slice(text, lineStart, runStart)).Length == 0;
        var closer = opensFence ? " " + new string('`', span.RunLength) : new string('`', span.RunLength - trailingRun);
        return string.Concat(text.AsSpan(0, end), closer, text.AsSpan(end));
    }

    /// <summary>Completes an unclosed $$ block.</summary>
    public static string HandleIncompleteBlockKatex(string text)
    {
        if (RemendScan.CountDoublePairs(text, '$') % 2 == 0)
        {
            return text;
        }
        // A partial closing $ needs one more
        if (text.EndsWith('$') && !text.EndsWith("$$", StringComparison.Ordinal))
        {
            return text + "$";
        }
        var firstDollarIndex = text.IndexOf("$$", StringComparison.Ordinal);
        var hasNewlineAfterStart = firstDollarIndex != -1 && text.IndexOf('\n', firstDollarIndex) != -1;
        if (hasNewlineAfterStart && !text.EndsWith('\n'))
        {
            return text + "\n$$";
        }
        return text + "$$";
    }

    /// <summary>Completes an unclosed $...$, when a lone $ opens math.</summary>
    public static string HandleIncompleteInlineKatex(string text) =>
        CountSingleDollars(text) % 2 == 1 ? text + "$" : text;

    /// <summary>Strips an HTML tag that's still streaming at the end of the text, like "text &lt;custom".</summary>
    public static string HandleIncompleteHtmlTag(string text)
    {
        // /<[a-zA-Z/][^>]*$/: the first tag start after the last >, which runs to the end of the text
        var match = NextTagStart(text, text.LastIndexOf('>') + 1);
        if (match == -1)
        {
            return text;
        }

        // Every later tag start is a candidate too, so walk forward to one that isn't in code or math: a comparison
        // such as \sum_{j<k} mustn't swallow the rest of the message
        var checkMath = text.Contains('$') || text.Contains("\\(", StringComparison.Ordinal)
            || text.Contains("\\[", StringComparison.Ordinal);
        for (var index = match; index < text.Length; index++)
        {
            if (text[index] != '<' || !StartsTag(text, index))
            {
                continue;
            }
            var scan = RemendScan.Get(text);
            if (scan.IsCodeAt(index) || (checkMath && scan.InMathAt(index)))
            {
                continue;
            }
            // The tag goes, with the white space before it
            return RemendText.JsTrimEnd(text[..index]);
        }
        return text;
    }

    /// <summary>
    /// Escapes a &gt; that's a comparison in a list item, like "- &gt; 25: expensive", which would otherwise start a
    /// block quote.
    /// </summary>
    public static string HandleComparisonOperators(string text)
    {
        if (text.Length == 0 || !text.Contains('>'))
        {
            return text;
        }
        return ListComparison().Replace(text, match =>
            RemendScan.Get(text).IsCodeAt(match.Index)
                ? match.Value
                : match.Groups["prefix"].Value + "\\>" + match.Groups["suffix"].Value);
    }

    /// <summary>
    /// A last line of one or two - or = under text would read as a setext heading underline while a list item or rule
    /// streams, so a zero-width space breaks it.
    /// </summary>
    public static string HandleIncompleteSetextHeading(string text)
    {
        var lastNewlineIndex = text.LastIndexOf('\n');
        if (text.Length == 0 || lastNewlineIndex == -1)
        {
            return text;
        }
        var lastLine = text[(lastNewlineIndex + 1)..];
        var previousContent = text[..lastNewlineIndex];
        var trimmedLastLine = RemendText.JsTrim(lastLine);

        switch (trimmedLastLine)
        {
            // Only dashes, 1 or 2. A trailing space has already broken the underline.
            case "-" or "--" when !IsShortRunWithSpace(lastLine, '-'):
            {
                var lines = previousContent.Split('\n');
                var previousLine = lines[^1];
                return RemendText.JsTrim(previousLine).Length > 0 && !IsOutsidePreviousContainer(previousLine, lastLine, lines)
                    ? text + "\u200b"
                    : text;
            }
            case "=" or "==" when !IsShortRunWithSpace(lastLine, '='):
                return RemendText.JsTrim(previousContent.Split('\n')[^1]).Length > 0 ? text + "\u200b" : text;
            default:
                return text;
        }
    }

    /// <summary>
    /// Escapes a single ~ between word characters, like 20~25°C, which GFM would read as strikethrough. Leaves ~~ alone,
    /// and keeps HTML tags and bare URLs as they are, since a backslash isn't an escape there.
    /// </summary>
    public static string HandleSingleTildeEscape(string text)
    {
        if (text.Length == 0 || !text.Contains('~'))
        {
            return text;
        }
        // remend's pattern scans code point by code point: at each one a tag or URL is kept whole, or a word character
        // before a ~ and another word character is escaped
        var output = new StringBuilder(text.Length + 8);
        RemendScan? scan = null;
        var position = 0;
        while (position < text.Length)
        {
            var kept = KeptSegment().Match(text, position);
            if (kept.Success)
            {
                output.Append(kept.Value);
                position += kept.Length;
                continue;
            }
            var before = RemendText.CodePointAt(text, position);
            var tilde = position + before.Length;
            if (IsWordCodePoint(before) && RemendText.At(text, tilde) == '~'
                && IsWordCodePoint(RemendText.CodePointAt(text, tilde + 1)))
            {
                scan ??= RemendScan.Get(text);
                output.Append(before).Append(scan.IsCodeAt(tilde) ? "~" : "\\~");
                position = tilde + 1;
                continue;
            }
            output.Append(before);
            position += before.Length;
        }
        return output.ToString();
    }

    // [\p{L}\p{N}_], per code point
    private static bool IsWordCodePoint(string codePoint) =>
        codePoint == "_" || (codePoint.Length > 0 && RemendText.IsLetterOrNumber(char.ConvertToUtf32(codePoint, 0)));

    // ^(\s*(?:[-*+]|\d+[.)]) +)>(=?\s*[$]?\d), gm: a line starts after any line terminator, and \s is JavaScript's
    [GeneratedRegex(@"(?<=\A|[\n\r\u2028\u2029])(?<prefix>[\t\n\v\f\r \u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000\ufeff]*(?:[-*+]|[0-9]+[.)]) +)>(?<suffix>=?[\t\n\v\f\r \u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000\ufeff]*[$]?[0-9])", RegexOptions.None, 1000)]
    private static partial Regex ListComparison();

    // The tags and URLs remend's tilde pattern keeps as they are, matched at one position: an HTML tag with attributes,
    // or a URL GFM autolinks (http:// after anything but a letter, www. at the start or after white space or ( * _ [ ] ~).
    // JavaScript's \s is spelled out, and a surrogate pair counts as the one character before a URL, as with /u.
    [GeneratedRegex("""\G(?:<[a-z][A-Za-z0-9_-]*[\t\n\v\f\r \u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000\ufeff][^<>\n]*>|(?:^|[^a-z]|[\uD800-\uDBFF][\uDC00-\uDFFF])https?://(?:[^\t\n\v\f\r \u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000\ufeff"'<>`()\[\]]|\([^\t\n\v\f\r \u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000\ufeff"'<>`()\[\]]*\))*|(?:^|[\t\n\r (*_\[\]~])www\.(?:[^\t\n\v\f\r \u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000\ufeff"'<>`()\[\]]|\([^\t\n\v\f\r \u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000\ufeff"'<>`()\[\]]*\))*)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex KeptSegment();

    private static bool StartsTag(string text, int index) =>
        index + 1 < text.Length && (RemendText.IsAsciiLetter(text[index + 1]) || text[index + 1] == '/');

    private static int NextTagStart(string text, int from)
    {
        for (var i = from; i < text.Length; i++)
        {
            if (text[i] == '<' && StartsTag(text, i))
            {
                return i;
            }
        }
        return -1;
    }

    // /^[\s_~*`]*$/
    private static bool IsWhitespaceOrMarkers(string text) =>
        text.All(c => RemendText.IsJsWhitespace(c) || c is '_' or '~' or '*' or '`');

    // A $ outside code that isn't half of a $$
    private static int CountSingleDollars(string text)
    {
        var scan = RemendScan.Get(text);
        var count = 0;
        var i = 0;
        while (i < text.Length)
        {
            if (text[i] == '\\')
            {
                // The escaped character is skipped with it
                i += 2;
                continue;
            }
            if (scan.Regions[i] == RemendScan.Prose && text[i] == '$')
            {
                if (i + 1 < text.Length && text[i + 1] == '$')
                {
                    i += 2;
                    continue;
                }
                count++;
            }
            i++;
        }
        return count;
    }

    private static Paragraph ParagraphIn(RemendScan.ContainerPrefix prefix) =>
        prefix.ListIndent > 0 || prefix.QuoteDepth > 0 ? Paragraph.Contained : Paragraph.Top;

    // An empty item can't interrupt a paragraph, but a paragraph inside a quote or list item ends at an unindented line,
    // which isn't lazy continuation text
    private static bool StartsEmptyItem(string content, Paragraph paragraph, RemendScan.ContainerPrefix prefix, int lineStart) =>
        IsEmptyItem(content)
        && (paragraph == Paragraph.None
            || (paragraph == Paragraph.Contained && prefix.QuoteDepth == 0 && prefix.ContentStart == lineStart));

    // /^#{1,6}(?:[ \t]|$)/
    private static bool IsHeading(string content)
    {
        var hashes = 0;
        while (hashes < content.Length && content[hashes] == '#')
        {
            hashes++;
        }
        return hashes is >= 1 and <= 6 && (hashes == content.Length || content[hashes] is ' ' or '\t');
    }

    // /^(?:(?:\*[ \t]*){3,}|(?:-[ \t]*){3,}|(?:_[ \t]*){3,})$/
    private static bool IsThematicBreak(string content)
    {
        if (content.Length == 0 || content[0] is not ('*' or '-' or '_'))
        {
            return false;
        }
        var marker = content[0];
        return content.All(c => c == marker || c is ' ' or '\t') && content.Count(c => c == marker) >= 3;
    }

    // /^(?:=+|-+)[ \t]*$/
    private static bool IsSetextUnderline(string content)
    {
        if (content.Length == 0 || content[0] is not ('=' or '-'))
        {
            return false;
        }
        var marker = content[0];
        var i = 0;
        while (i < content.Length && content[i] == marker)
        {
            i++;
        }
        return content[i..].All(c => c is ' ' or '\t');
    }

    // /^(?:[*+-]|\d{1,9}[.)])$/
    private static bool IsEmptyItem(string content)
    {
        if (content is "*" or "+" or "-")
        {
            return true;
        }
        var digits = 0;
        while (digits < content.Length && content[digits] is >= '0' and <= '9')
        {
            digits++;
        }
        return digits is >= 1 and <= 9 && digits == content.Length - 1 && content[^1] is '.' or ')';
    }

    // The setext handler's zero-width space after a streaming dash stands in for the list item or rule it starts
    private static bool IsDashPlaceholder(string content) => content is "-\u200b" or "--\u200b";

    // /^[\s]*-{1,2}[\s]+$/ (or with =): the run of one or two is followed by white space
    private static bool IsShortRunWithSpace(string line, char marker)
    {
        var i = 0;
        while (i < line.Length && RemendText.IsJsWhitespace(line[i]))
        {
            i++;
        }
        var run = 0;
        while (i < line.Length && line[i] == marker)
        {
            i++;
            run++;
        }
        var rest = line[i..];
        return run is 1 or 2 && rest.Length > 0 && rest.All(RemendText.IsJsWhitespace);
    }

    // /^ {0,3}(?:[-+*]|(\d{1,9})[.)])(?: +|\t)/: the whole match's length and the ordered marker's digits, or null
    private static (int Length, string? Digits)? ListItem(string line)
    {
        var i = 0;
        while (i < line.Length && i < 3 && line[i] == ' ')
        {
            i++;
        }
        string? digits = null;
        // Not a bullet, so an ordered marker: 1 to 9 digits, then a period or a right parenthesis
        if (i >= line.Length || line[i] is not ('-' or '+' or '*'))
        {
            var start = i;
            while (i < line.Length && line[i] is >= '0' and <= '9')
            {
                i++;
            }
            if (i - start is < 1 or > 9 || i >= line.Length || line[i] is not ('.' or ')'))
            {
                return null;
            }
            digits = line[start..i];
        }
        i++;
        if (i < line.Length && line[i] == '\t')
        {
            return (i + 1, digits);
        }
        var spaces = i;
        while (i < line.Length && line[i] == ' ')
        {
            i++;
        }
        return i > spaces ? (i, digits) : null;
    }

    // /^ {0,3}>/
    private static bool IsBlockQuote(string line)
    {
        var i = 0;
        while (i < line.Length && i < 3 && line[i] == ' ')
        {
            i++;
        }
        return i < line.Length && line[i] == '>';
    }

    // Column width of leading white space, expanding tabs to the next multiple of 4
    private static int IndentationWidth(string line) =>
        line.TakeWhile(c => c is ' ' or '\t').Aggregate(0, (width, c) => width + (c == '\t' ? 4 - width % 4 : 1));

    // An ordered marker other than 1 can't interrupt a paragraph, so "2. item" right after prose is paragraph text.
    // Walk back to the start of the ordered run and check what precedes it.
    private static bool StartsOrderedList(string[] previousLines)
    {
        for (var index = previousLines.Length - 1; index >= 0; index--)
        {
            var line = previousLines[index];
            var match = ListItem(line);
            if (match?.Digits is not { } digits)
            {
                // The line before the run: only a block boundary or another container lets the run start a list
                return RemendText.JsTrim(line).Length == 0 || match is not null || IsBlockQuote(line);
            }
            // CommonMark wants the literal marker 1 to interrupt a paragraph, so 01. doesn't count
            if (digits == "1")
            {
                return true;
            }
        }
        return true;
    }

    // A setext underline can't be a lazy continuation line: after a list item or block quote, a dash not indented into
    // it starts a new list item, so no heading can form
    private static bool IsOutsidePreviousContainer(string previousLine, string lastLine, string[] previousLines)
    {
        if (ListItem(previousLine) is not { } listItem)
        {
            return IsBlockQuote(previousLine);
        }
        // An ordered marker that can't start a list here is paragraph text, which holds no container
        return (listItem.Digits is null || StartsOrderedList(previousLines)) && IndentationWidth(lastLine) < listItem.Length;
    }
}
