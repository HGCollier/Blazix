// Ported to C# from remend, part of Streamdown (commit 825735d, after 1.5.1): https://github.com/vercel/streamdown/tree/main/packages/remend
// Copyright 2023 Vercel, Inc. Licensed under the Apache License, Version 2.0: http://www.apache.org/licenses/LICENSE-2.0

namespace Blazix.Registry;

/// <summary>
/// remend's single-pass classification of a text into code and prose: every position gets a region, so each
/// handler can ask in O(1) whether a candidate delimiter sits in prose or in code. Lazy masks answer the same for
/// math, link URLs, HTML tags and bare URLs. Fences and spans follow CommonMark.
/// </summary>
internal sealed class RemendScan
{
    public const byte Prose = 0;

    /// <summary>The ``` or ~~~ run that opens or closes a fence.</summary>
    private const byte FenceMarker = 1;

    /// <summary>The info string on a fence opener line: neither prose nor code body.</summary>
    private const byte FenceInfo = 2;

    private const byte FenceBody = 3;

    /// <summary>A complete inline code span, with its backticks.</summary>
    private const byte CodeSpan = 4;

    /// <summary>An inline code span whose closing run hasn't arrived yet.</summary>
    public const byte CodeSpanOpen = 5;

    /// <summary>What a position past either end of the text reads as: no region.</summary>
    private const byte Outside = byte.MaxValue;

    private const string AutolinkTrail = "!\"')*,.:;?_~]";
    private const string WwwPrevious = " \t\n\r(*_[]~";

    // The masks share this empty array when their trigger isn't in the text, so plain prose skips building them.
    private static readonly byte[] EmptyMask = [];

    // The most recent scan. Handlers ask many positions of the same text, and each handler's output is the next one's
    // input, so one entry gives O(1) queries within a handler. Per thread, since a server renders on many.
    [ThreadStatic] private static RemendScan? _cached;

    private byte[]? _mathMask;
    private byte[]? _mathMaskWithoutDollar;
    private byte[]? _linkUrlMask;
    private byte[]? _htmlTagMask;
    private byte[]? _autolinkMask;

    private RemendScan(string text)
    {
        Text = text;
        Regions = new byte[text.Length];
        OpenFence = PaintFences(text, Regions);
        OpenSpan = PaintSpans(text, Regions);
    }

    public string Text { get; }

    public byte[] Regions { get; }

    /// <summary>The fence still open at the end of the text, if any.</summary>
    public Fence? OpenFence { get; }

    /// <summary>The inline code span still open at the end of the text, if any.</summary>
    public Span? OpenSpan { get; }

    /// <param name="Char">The fence character, ` or ~.</param>
    /// <param name="Length">The opening run's length; a closer must be at least this long.</param>
    /// <param name="ListIndent">Content column of the list item the opener line starts, or 0.</param>
    /// <param name="QuoteDepth">Block quote markers before the opener; each body line repeats them.</param>
    public sealed record Fence(char Char, int Length, int ListIndent, int QuoteDepth);

    /// <param name="Start">Index of the opening run's first backtick.</param>
    /// <param name="RunLength">The opening run's length; the closer must match it exactly.</param>
    public sealed record Span(int Start, int RunLength);

    /// <summary>
    /// The markers that open a line: where its content starts after them and their indentation, the content column of
    /// the list item it starts, and its block quote depth.
    /// </summary>
    public readonly record struct ContainerPrefix(int ContentStart, int ListIndent, int QuoteDepth);

    /// <summary>The scan of <paramref name="text"/>, reusing the last one when the text is the same.</summary>
    public static RemendScan Get(string text)
    {
        if (_cached is { } cached && string.Equals(cached.Text, text, StringComparison.Ordinal))
        {
            return cached;
        }
        var scan = new RemendScan(text);
        _cached = scan;
        return scan;
    }

    /// <summary>Drops the cached scan, so a long message isn't kept between calls.</summary>
    public static void ClearCache() => _cached = null;

    /// <summary>The region at <paramref name="position"/>, or none past either end.</summary>
    public byte RegionAt(int position) => position >= 0 && position < Regions.Length ? Regions[position] : Outside;

    /// <summary>Whether a fence or inline span holds the position. Past the end, whether one is still open.</summary>
    public bool IsCodeAt(int position)
    {
        if (position >= Regions.Length)
        {
            return OpenFence is not null || OpenSpan is not null;
        }
        return position >= 0 && Regions[position] != Prose;
    }

    /// <summary>Whether a fenced code block holds the position: its marker, info string or body.</summary>
    public bool IsFenceAt(int position)
    {
        if (position >= Regions.Length)
        {
            return OpenFence is not null;
        }
        if (position < 0)
        {
            return false;
        }
        var region = Regions[position];
        return region is FenceMarker or FenceInfo or FenceBody;
    }

    public bool IsCompleteSpanAt(int position) => RegionAt(position) == CodeSpan;

    /// <summary>Whether the character at <paramref name="position"/> follows an odd run of backslashes.</summary>
    public static bool IsEscaped(string text, int position)
    {
        var backslashes = 0;
        for (var i = position - 1; i >= 0 && i < text.Length && text[i] == '\\'; i--)
        {
            backslashes++;
        }
        return backslashes % 2 == 1;
    }

    /// <summary>Non-overlapping pairs of <paramref name="marker"/> (**, ~~, $$) in prose.</summary>
    public static int CountDoublePairs(string text, char marker)
    {
        var scan = Get(text);
        var pair = new string(marker, 2);
        var count = 0;
        var i = text.IndexOf(pair, StringComparison.Ordinal);
        while (i != -1)
        {
            // Inside math a backslash is TeX, so only Markdown markers can be escaped
            var escaped = marker != '$' && IsEscaped(text, i);
            if (scan.Regions[i] == Prose && !escaped)
            {
                count++;
                i += 2;
            }
            else
            {
                i++;
            }
            i = RemendText.IndexOf(text, pair, i);
        }
        return count;
    }

    /// <summary>
    /// The block quote and list markers that open a line, walked in one forward pass: a regex with nested
    /// repetition over them backtracks exponentially on a line of repeated list markers.
    /// </summary>
    public static ContainerPrefix SkipContainerPrefix(string text, int lineStart, int lineEnd)
    {
        var quoteDepth = 0;
        var afterQuotes = lineStart;
        var startsItem = false;
        var i = lineStart;
        while (true)
        {
            while (i < lineEnd && RemendText.At(text, i) == ' ')
            {
                i++;
            }
            if (RemendText.At(text, i) == '>')
            {
                quoteDepth++;
                i += RemendText.At(text, i + 1) == ' ' ? 2 : 1;
                afterQuotes = i;
                startsItem = false;
                continue;
            }
            var afterMarker = i < lineEnd ? SkipListMarker(text, i) : -1;
            if (afterMarker == -1)
            {
                return new ContainerPrefix(i, startsItem ? i - afterQuotes : 0, quoteDepth);
            }
            i = afterMarker;
            startsItem = true;
        }
    }

    /// <summary>
    /// Whether the position is in math: $...$, $$...$$, \(...\) or \[...\]. <paramref name="singleDollar"/> decides
    /// whether a lone $ opens it.
    /// </summary>
    public bool InMathAt(int position, bool singleDollar = true)
    {
        if (position < 0 || position >= Text.Length)
        {
            return false;
        }
        ref var mask = ref singleDollar ? ref _mathMask : ref _mathMaskWithoutDollar;
        mask ??= HasMathDelimiters(Text) ? BuildMathMask(singleDollar) : EmptyMask;
        return position < mask.Length && mask[position] == 1;
    }

    /// <summary>Whether the position is inside the (url) of a [text](url).</summary>
    public bool InLinkUrlAt(int position)
    {
        if (position < 0 || position >= Text.Length)
        {
            return false;
        }
        _linkUrlMask ??= Text.Contains("](", StringComparison.Ordinal) ? BuildLinkUrlMask() : EmptyMask;
        return position < _linkUrlMask.Length && _linkUrlMask[position] == 1;
    }

    /// <summary>Whether the position is inside an HTML tag: after a &lt; that starts one, through its &gt;.</summary>
    public bool InHtmlTagAt(int position)
    {
        if (position < 0 || position >= Text.Length)
        {
            return false;
        }
        _htmlTagMask ??= Text.Contains('<') ? BuildHtmlTagMask() : EmptyMask;
        return position < _htmlTagMask.Length && _htmlTagMask[position] == 1;
    }

    /// <summary>Whether the position is inside a bare http://, https:// or www. URL, which GFM links without markup.</summary>
    public bool InAutolinkAt(int position)
    {
        if (position < 0 || position >= Text.Length)
        {
            return false;
        }
        _autolinkMask ??= HasAutolinkHint(Text) ? BuildAutolinkMask() : EmptyMask;
        return position < _autolinkMask.Length && _autolinkMask[position] == 1;
    }

    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    // Index just past a list marker and its space at `start`, or -1
    private static int SkipListMarker(string text, int start)
    {
        var i = start;
        if (RemendText.At(text, i) is '-' or '*' or '+')
        {
            i++;
        }
        else
        {
            while (IsDigit(RemendText.At(text, i)) && i - start < 9)
            {
                i++;
            }
            if (i == start || RemendText.At(text, i) is not ('.' or ')'))
            {
                return -1;
            }
            i++;
        }
        return RemendText.At(text, i) == ' ' ? i + 1 : -1;
    }

    // Index just past up to `depth` block quote markers at the start of a line, or -1 if the line carries fewer
    private static int SkipQuoteMarkers(string text, int lineStart, int lineEnd, int depth)
    {
        var i = lineStart;
        for (var found = 0; found < depth; found++)
        {
            while (i < lineEnd && RemendText.At(text, i) == ' ')
            {
                i++;
            }
            if (RemendText.At(text, i) != '>')
            {
                return -1;
            }
            i++;
            if (RemendText.At(text, i) == ' ')
            {
                i++;
            }
        }
        return i;
    }

    private static void PaintFenceOpener(byte[] regions, int lineStart, int lineEnd, int indentLength, int markerLength)
    {
        var markerStart = lineStart + indentLength;
        RemendText.Fill(regions, FenceMarker, markerStart, markerStart + markerLength);
        // The info string and the line ending belong to the fence.
        RemendText.Fill(regions, FenceInfo, markerStart + markerLength, Math.Min(lineEnd + 1, regions.Length));
    }

    // Whether a line inside an open fence closes it: optional indent, then a run of the fence character at least as
    // long as the opener, then only whitespace
    private static bool IsFenceCloser(string text, int contentStart, int lineEnd, Fence fence)
    {
        var i = contentStart;
        while (i < lineEnd && RemendText.At(text, i) == ' ')
        {
            i++;
        }
        var runLength = 0;
        while (i < lineEnd && RemendText.At(text, i) == fence.Char)
        {
            i++;
            runLength++;
        }
        if (runLength < fence.Length)
        {
            return false;
        }
        while (i < lineEnd)
        {
            if (RemendText.At(text, i) is not (' ' or '\t' or '\r'))
            {
                return false;
            }
            i++;
        }
        return true;
    }

    private static Fence? OpenFenceAt(string text, byte[] regions, int lineStart, int lineEnd)
    {
        var contentEnd = lineEnd > lineStart && RemendText.At(text, lineEnd - 1) == '\r' ? lineEnd - 1 : lineEnd;
        var prefix = SkipContainerPrefix(text, lineStart, contentEnd);
        var line = RemendText.Slice(text, prefix.ContentStart, contentEnd);
        // ^(`{3,}|~{3,})(.*)$, where . matches no line terminator
        if (line.Length < 3 || line[0] is not ('`' or '~'))
        {
            return null;
        }
        var fenceChar = line[0];
        var run = 0;
        while (run < line.Length && line[run] == fenceChar)
        {
            run++;
        }
        var info = line[run..];
        if (run < 3 || info.AsSpan().IndexOfAny("\n\r\u2028\u2029") >= 0)
        {
            return null;
        }
        // A backtick fence's info string can't hold a backtick: such a line is inline code
        if (fenceChar == '`' && info.Contains('`'))
        {
            return null;
        }
        PaintFenceOpener(regions, lineStart, lineEnd, prefix.ContentStart - lineStart, run);
        return new Fence(fenceChar, run, prefix.ListIndent, prefix.QuoteDepth);
    }

    // Where a body line's content starts inside its fence's containers, or -1 if the line leaves them and so ends
    // the fence
    private static int FenceContentStart(string text, int lineStart, int lineEnd, Fence fence)
    {
        var contentStart = SkipQuoteMarkers(text, lineStart, lineEnd, fence.QuoteDepth);
        if (contentStart == -1 || fence.ListIndent == 0)
        {
            return contentStart;
        }
        var i = contentStart;
        while (i < lineEnd && RemendText.At(text, i) == ' ')
        {
            i++;
        }
        var blank = i == lineEnd || (RemendText.At(text, i) == '\r' && i + 1 == lineEnd);
        return blank || i - contentStart >= fence.ListIndent ? contentStart : -1;
    }

    private static Fence? PaintFences(string text, byte[] regions)
    {
        var n = text.Length;
        Fence? openFence = null;
        var lineStart = 0;
        while (lineStart < n)
        {
            var lineEnd = text.IndexOf('\n', lineStart);
            if (lineEnd == -1)
            {
                lineEnd = n;
            }
            var contentStart = openFence is not null ? FenceContentStart(text, lineStart, lineEnd, openFence) : -1;
            if (openFence is not null && contentStart == -1)
            {
                // The block quote or list item ended, and took the fence with it
                openFence = null;
            }

            if (openFence is null)
            {
                openFence = OpenFenceAt(text, regions, lineStart, lineEnd);
            }
            else if (IsFenceCloser(text, contentStart, lineEnd, openFence))
            {
                RemendText.Fill(regions, FenceMarker, lineStart, lineEnd);
                openFence = null;
            }
            else
            {
                RemendText.Fill(regions, FenceBody, lineStart, Math.Min(lineEnd + 1, n));
            }
            lineStart = lineEnd + 1;
        }
        return openFence;
    }

    private static int MeasureBacktickRun(string text, int start)
    {
        var end = start + 1;
        while (end < text.Length && text[end] == '`')
        {
            end++;
        }
        return end;
    }

    // A blank line ends the paragraph, and with it any chance of closing a span
    private static bool IsParagraphBreakAt(string text, int newlineIndex)
    {
        var j = newlineIndex + 1;
        while (j < text.Length && text[j] is ' ' or '\t' or '\r')
        {
            j++;
        }
        return j < text.Length && text[j] == '\n';
    }

    // Outside a span only a backtick changes anything, so jump to the next prose backtick that could open one,
    // with the escape the scan would have seen on the character before it. -1 when none remains.
    private static int NextSpanOpener(string text, byte[] regions, int from)
    {
        var i = from;
        while (true)
        {
            var next = RemendText.IndexOf(text, '`', i);
            if (next == -1)
            {
                return -1;
            }
            var escaped = next > i && regions[next - 1] == Prose && IsEscaped(text, next);
            if (regions[next] == Prose && !escaped)
            {
                return next;
            }
            i = next + 1;
        }
    }

    private static Span? PaintSpans(string text, byte[] regions)
    {
        var n = text.Length;
        var spanStart = -1;
        var spanRunLength = 0;
        var i = 0;
        while (i < n)
        {
            if (spanStart < 0)
            {
                i = NextSpanOpener(text, regions, i);
                if (i == -1)
                {
                    break;
                }
                var openerEnd = MeasureBacktickRun(text, i);
                spanStart = i;
                spanRunLength = openerEnd - i;
                i = openerEnd;
                continue;
            }

            // Inside a span from here on. Backslashes are literal in code.
            if (regions[i] != Prose)
            {
                // A span can't cross into a fence, so it stays open up to here
                RemendText.Fill(regions, CodeSpanOpen, spanStart, i);
                spanStart = -1;
                i++;
                continue;
            }
            if (text[i] == '\n' && IsParagraphBreakAt(text, i))
            {
                // The unmatched opener stays literal prose in its finished paragraph
                spanStart = -1;
                i++;
                continue;
            }
            if (text[i] != '`')
            {
                i++;
                continue;
            }

            var runEnd = MeasureBacktickRun(text, i);
            // A run of another length is literal inside the open span
            if (runEnd - i == spanRunLength)
            {
                RemendText.Fill(regions, CodeSpan, spanStart, runEnd);
                spanStart = -1;
            }
            i = runEnd;
        }

        if (spanStart < 0)
        {
            return null;
        }
        RemendText.Fill(regions, CodeSpanOpen, spanStart, n);
        return new Span(spanStart, spanRunLength);
    }

    private enum MathContext
    {
        None,
        InlineDollar,
        BlockDollar,
        InlineLatex,
        BlockLatex,
    }

    private static bool HasMathDelimiters(string text) =>
        text.Contains('$') || text.Contains("\\(", StringComparison.Ordinal) || text.Contains("\\[", StringComparison.Ordinal);

    private static MathContext? LatexMathContext(MathContext context, char next) => (next, context) switch
    {
        ('[', MathContext.None) => MathContext.BlockLatex,
        (']', MathContext.BlockLatex) => MathContext.None,
        ('(', MathContext.None) => MathContext.InlineLatex,
        (')', MathContext.InlineLatex) => MathContext.None,
        _ => null,
    };

    private static MathContext DollarMathContext(MathContext context, bool isBlockDelimiter)
    {
        if (isBlockDelimiter)
        {
            return context == MathContext.BlockDollar ? MathContext.None : MathContext.BlockDollar;
        }
        if (context == MathContext.BlockDollar)
        {
            return context;
        }
        return context == MathContext.InlineDollar ? MathContext.None : MathContext.InlineDollar;
    }

    // A math delimiter or an escaped dollar at i: the context after it, and its length. Null when there's none.
    private static (MathContext Context, int Length)? MathDelimiterAt(string text, int i, MathContext context, bool singleDollar)
    {
        var next = RemendText.At(text, i + 1);
        var isBlockDelimiter = next == '$';
        return text[i] switch
        {
            '\\' when next == '$' => (context, 2),
            '\\' => LatexMathContext(context, next) is { } latex ? (latex, 2) : null,
            // A single dollar is math only when single-dollar math is on
            '$' when context is not (MathContext.InlineLatex or MathContext.BlockLatex) && (isBlockDelimiter || singleDollar) =>
                (DollarMathContext(context, isBlockDelimiter), isBlockDelimiter ? 2 : 1),
            _ => null,
        };
    }

    // Delimiters inside code are literal and don't change the math state. A two-character delimiter marks its second
    // character with the context it starts.
    private byte[] BuildMathMask(bool singleDollar)
    {
        var n = Text.Length;
        var mask = new byte[n];
        var context = MathContext.None;
        var i = 0;
        while (i < n)
        {
            mask[i] = context == MathContext.None ? (byte)0 : (byte)1;
            var delimiter = Regions[i] == Prose ? MathDelimiterAt(Text, i, context, singleDollar) : null;
            if (delimiter is not { } found)
            {
                i++;
                continue;
            }
            context = found.Context;
            if (found.Length == 2 && i + 1 < n)
            {
                mask[i + 1] = context == MathContext.None ? (byte)0 : (byte)1;
            }
            i += found.Length;
        }
        return mask;
    }

    // The URL positions of one line: those between a "](" and the next ")" on the line. A backward pass knows whether
    // a ")" still follows a position, and a forward one whether the nearest paren before it is a "](".
    private void PaintLinkUrlLine(int lineStart, int lineEnd, byte[] mask)
    {
        var closerFollows = new bool[lineEnd - lineStart];
        var seenCloser = false;
        for (var i = lineEnd - 1; i >= lineStart; i--)
        {
            if (Text[i] == ')' && Regions[i] == Prose)
            {
                seenCloser = true;
            }
            closerFollows[i - lineStart] = seenCloser;
        }

        var inUrl = false;
        for (var i = lineStart; i < lineEnd; i++)
        {
            if (inUrl && closerFollows[i - lineStart])
            {
                mask[i] = 1;
            }
            if (Regions[i] != Prose)
            {
                continue;
            }
            inUrl = Text[i] switch
            {
                ')' => false,
                '(' => i > 0 && Text[i - 1] == ']',
                _ => inUrl,
            };
        }
    }

    // Delimiters inside code are literal and never open or close a URL.
    private byte[] BuildLinkUrlMask()
    {
        var n = Text.Length;
        var mask = new byte[n];
        var lineStart = 0;
        while (lineStart < n)
        {
            var lineEnd = Text.IndexOf('\n', lineStart);
            if (lineEnd == -1)
            {
                lineEnd = n;
            }
            PaintLinkUrlLine(lineStart, lineEnd, mask);
            lineStart = lineEnd + 1;
        }
        return mask;
    }

    // From a < that starts a plausible tag (a letter or /) through its >, on one line. Angle brackets in code are
    // literal and never open or close a tag.
    private byte[] BuildHtmlTagMask()
    {
        var n = Text.Length;
        var mask = new byte[n];
        var inTag = false;
        for (var i = 0; i < n; i++)
        {
            if (Text[i] == '\n')
            {
                inTag = false;
                continue;
            }
            mask[i] = inTag ? (byte)1 : (byte)0;
            if (Regions[i] != Prose)
            {
                continue;
            }
            inTag = Text[i] switch
            {
                '>' => false,
                '<' => i + 1 < n && (RemendText.IsAsciiLetter(Text[i + 1]) || Text[i + 1] == '/'),
                _ => inTag,
            };
        }
        return mask;
    }

    // /:\/\/|www\./i
    private static bool HasAutolinkHint(string text) =>
        text.Contains("://", StringComparison.Ordinal) || text.Contains("www.", StringComparison.OrdinalIgnoreCase);

    // The next match of /https?:\/\/|www\./gi at or after `from`: where it starts and how long it is
    private static (int Index, int Length)? NextAutolinkStart(string text, int from)
    {
        for (var i = from; i < text.Length; i++)
        {
            if (RemendText.StartsWithAscii(text, i, "http"))
            {
                // The s is optional
                var slashes = RemendText.StartsWithAscii(text, i + 4, "s") ? i + 5 : i + 4;
                if (RemendText.StartsWithAscii(text, slashes, "://"))
                {
                    return (i, slashes + 3 - i);
                }
            }
            if (RemendText.StartsWithAscii(text, i, "www."))
            {
                return (i, 4);
            }
        }
        return null;
    }

    // Letters and digits skip the Unicode test, which dominates the scan
    private static bool IsDomainChar(char c) =>
        RemendText.IsAsciiLetter(c) || IsDigit(c) || c is '-' or '.' or '_' || !RemendText.IsWhitespaceOrPunctuation(c);

    // Whether a literal autolink can start at the http://, https:// or www. at `start`, given the characters around it
    private static bool OpensAutolink(string text, int start, int prefixLength)
    {
        if (start + prefixLength >= text.Length)
        {
            return false;
        }
        var next = text[start + prefixLength];
        var previous = RemendText.At(text, start - 1);
        if (prefixLength != 4)
        {
            return (start == 0 || !RemendText.IsAsciiLetter(previous)) && next > ' ' && next != '\x7f'
                && !RemendText.IsWhitespaceOrPunctuation(next);
        }
        if (start == 0 || WwwPrevious.Contains(previous))
        {
            return true;
        }
        // Otherwise only block quote markers may come before it on its line
        var i = start;
        while (i > 0 && text[i - 1] is '>' or ' ')
        {
            i--;
        }
        return previous == '>' && (i == 0 || text[i - 1] == '\n');
    }

    // Where the punctuation GFM drops from the end of [start, end) begins
    private static int TrimAutolinkTrail(string text, int start, int end)
    {
        var i = end;
        while (i > start)
        {
            if (text[i - 1] == ';')
            {
                // A character reference like &amp; trails as a whole
                var j = i - 2;
                while (j >= start && RemendText.IsAsciiLetter(text[j]))
                {
                    j--;
                }
                if (j < i - 2 && j >= start && text[j] == '&')
                {
                    i = j;
                    continue;
                }
            }
            if (!AutolinkTrail.Contains(text[i - 1]))
            {
                break;
            }
            i--;
        }
        return i;
    }

    // The first character that ends a URL, at or after `from`: /[\s<]|\][([]/
    private static int AutolinkEnd(string text, int from)
    {
        for (var i = from; i < text.Length; i++)
        {
            var c = text[i];
            if (RemendText.IsJsWhitespace(c) || c == '<' || (c == ']' && i + 1 < text.Length && text[i + 1] is '(' or '['))
            {
                return i;
            }
        }
        return text.Length;
    }

    private sealed class AutolinkRun
    {
        public int End { get; set; } = -1;
        public int TrimmedEnd { get; set; } = -1;
    }

    // Where the literal autolink whose domain starts at `domainStart` ends, or -1 when GFM doesn't link it, and where
    // the next one can start
    private static (int End, int SkipTo) MeasureAutolink(string text, int domainStart, AutolinkRun run)
    {
        var domainEnd = domainStart;
        while (domainEnd < text.Length && IsDomainChar(text[domainEnd]))
        {
            domainEnd++;
        }
        // A rejected domain can leave more candidates in the same URL run, so its bounds are reused
        if (domainEnd > run.End)
        {
            run.End = AutolinkEnd(text, domainEnd);
            run.TrimmedEnd = TrimAutolinkTrail(text, domainStart, run.End);
        }
        var end = Math.Max(domainStart, run.TrimmedEnd);
        // An underscore in the domain's last two segments rejects the link. A www. inside that domain can only link
        // if it starts after the underscore.
        var dots = 0;
        for (var i = Math.Min(domainEnd, end) - 1; i >= domainStart; i--)
        {
            if (text[i] == '_')
            {
                return (-1, i + 1);
            }
            if (text[i] == '.' && ++dots == 2)
            {
                break;
            }
        }
        return (end, end);
    }

    // GFM's literal autolinks: a marker in a bare URL is part of it, like the _ in https://example.com/_next, but
    // trailing punctuation is left out, so the ** in **https://example.com** still closes. The rules are micromark's,
    // and like micromark it tests UTF-16 code units, so an emoji is neither whitespace nor punctuation.
    private byte[] BuildAutolinkMask()
    {
        var mask = new byte[Text.Length];
        var run = new AutolinkRun();
        var lastIndex = 0;
        while (NextAutolinkStart(Text, lastIndex) is var (start, length))
        {
            lastIndex = start + length;
            // An unclosed code span is literal text
            var inProse = Regions[start] is Prose or CodeSpanOpen;
            if (!inProse || !OpensAutolink(Text, start, length) || InHtmlTagAt(start) || InLinkUrlAt(start))
            {
                continue;
            }
            // The www. of a www. match is part of the domain
            var domainStart = length == 4 ? start : start + length;
            var (end, skipTo) = MeasureAutolink(Text, domainStart, run);
            if (end != -1)
            {
                RemendText.Fill(mask, 1, start, end);
            }
            // Resuming past each URL keeps the scan linear
            lastIndex = Math.Max(lastIndex, skipTo);
        }
        return mask;
    }
}
