// Ported to C# from remend, part of Streamdown (commit 825735d, after 1.5.1): https://github.com/vercel/streamdown/tree/main/packages/remend
// Copyright 2023 Vercel, Inc. Licensed under the Apache License, Version 2.0: http://www.apache.org/licenses/LICENSE-2.0

using System.Globalization;
using System.Text;

namespace Blazix.Registry;

/// <summary>
/// JavaScript's string rules, which remend is written against: out-of-range reads, slices that clamp, its \s and
/// trim, and Unicode classes tested per code point. The port keeps them so it heals exactly as remend does.
/// </summary>
internal static class RemendText
{
    /// <summary>The character at <paramref name="index"/>, or '\0' past either end, where JavaScript reads undefined.</summary>
    public static char At(string text, int index) => index >= 0 && index < text.Length ? text[index] : '\0';

    /// <summary>JavaScript's slice: negative indexes count from the end, and the range clamps to the text.</summary>
    public static string Slice(string text, int start, int end)
    {
        start = start < 0 ? Math.Max(text.Length + start, 0) : Math.Min(start, text.Length);
        end = end < 0 ? Math.Max(text.Length + end, 0) : Math.Min(end, text.Length);
        return end > start ? text[start..end] : "";
    }

    public static string Slice(string text, int start) => Slice(text, start, text.Length);

    /// <summary>JavaScript's indexOf: a start past the end finds nothing.</summary>
    public static int IndexOf(string text, char value, int from) =>
        from >= text.Length ? -1 : text.IndexOf(value, Math.Max(from, 0));

    public static int IndexOf(string text, string value, int from) =>
        from > text.Length ? -1 : text.IndexOf(value, Math.Max(from, 0), StringComparison.Ordinal);

    /// <summary>JavaScript's lastIndexOf: the last match at or before <paramref name="from"/>, which clamps to the text.</summary>
    public static int LastIndexOf(string text, char value, int from) =>
        text.Length == 0 ? -1 : text.LastIndexOf(value, Math.Clamp(from, 0, text.Length - 1));

    /// <summary>Fills [start, end) of <paramref name="array"/>, clamped to it, as a typed array's fill does.</summary>
    public static void Fill(byte[] array, byte value, int start, int end)
    {
        start = Math.Clamp(start, 0, array.Length);
        end = Math.Clamp(end, 0, array.Length);
        if (end > start)
        {
            Array.Fill(array, value, start, end - start);
        }
    }

    /// <summary>JavaScript's \s: its white space and line terminators, which differ a little from .NET's.</summary>
    public static bool IsJsWhitespace(char c) => c switch
    {
        '\t' or '\n' or '\v' or '\f' or '\r' or ' ' or '\u00a0' or '\u1680' or '\u2028' or '\u2029' or '\u202f' or '\u205f'
            or '\u3000' or '\ufeff' => true,
        >= '\u2000' and <= '\u200a' => true,
        _ => false,
    };

    /// <summary>Whether <c>/\s/.test(text)</c> would match: any of its characters is white space.</summary>
    public static bool HasJsWhitespace(string text) => text.Any(IsJsWhitespace);

    /// <summary>JavaScript's trim, with its white space.</summary>
    public static string JsTrim(string text)
    {
        var start = 0;
        var end = text.Length;
        while (start < end && IsJsWhitespace(text[start]))
        {
            start++;
        }
        while (end > start && IsJsWhitespace(text[end - 1]))
        {
            end--;
        }
        return text[start..end];
    }

    /// <summary>JavaScript's trimEnd, with its white space.</summary>
    public static string JsTrimEnd(string text)
    {
        var end = text.Length;
        while (end > 0 && IsJsWhitespace(text[end - 1]))
        {
            end--;
        }
        return text[..end];
    }

    public static bool IsAsciiLetter(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    public static bool IsAsciiLetterOrDigit(char c) => IsAsciiLetter(c) || c is >= '0' and <= '9';

    /// <summary>
    /// Whether <paramref name="text"/> has <paramref name="ascii"/> at <paramref name="index"/>, ignoring ASCII case only:
    /// JavaScript's /i without /u doesn't fold a non-ASCII letter like ſ into s, as an ordinal compare would.
    /// </summary>
    public static bool StartsWithAscii(string text, int index, string ascii) =>
        index + ascii.Length <= text.Length && Ascii.IsValid(text.AsSpan(index, ascii.Length))
        && string.Compare(text, index, ascii, 0, ascii.Length, StringComparison.OrdinalIgnoreCase) == 0;

    /// <summary>The code point at <paramref name="index"/> as a string: a surrogate pair whole, as codePointAt reads it.</summary>
    public static string CodePointAt(string text, int index)
    {
        if (index >= text.Length || index < 0)
        {
            return "";
        }
        return char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1])
            ? text.Substring(index, 2)
            : text[index].ToString();
    }

    /// <summary>The character before <paramref name="index"/>, a surrogate pair whole, or "" at the start.</summary>
    public static string CharBefore(string text, int index)
    {
        if (index <= 0)
        {
            return "";
        }
        return char.IsLowSurrogate(text[index - 1]) && index >= 2 ? text.Substring(index - 2, 2) : text[index - 1].ToString();
    }

    /// <summary>Whether <c>/[\p{P}\p{S}]/u</c> matches any code point of <paramref name="text"/>.</summary>
    public static bool HasPunctuationOrSymbol(string text) => CodePoints(text).Any(IsPunctuationOrSymbol);

    /// <summary>Whether <c>/[\s\p{P}\p{S}]/u</c> matches this one UTF-16 unit. A lone surrogate is neither.</summary>
    public static bool IsWhitespaceOrPunctuation(char c) => IsJsWhitespace(c) || (!char.IsSurrogate(c) && IsPunctuationOrSymbol(c));

    /// <summary>Whether the first code point of <paramref name="text"/> is a letter or number, as <c>/^[\p{L}\p{N}]/u</c> tests.</summary>
    public static bool StartsWithLetterOrNumber(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }
        var first = char.IsHighSurrogate(text[0]) && text.Length > 1 && char.IsLowSurrogate(text[1])
            ? char.ConvertToUtf32(text[0], text[1])
            : text[0];
        return IsLetterOrNumber(first);
    }

    /// <summary>\p{L} or \p{N}. A lone surrogate is neither.</summary>
    public static bool IsLetterOrNumber(int codePoint)
    {
        if (codePoint is >= 0xd800 and <= 0xdfff)
        {
            return false;
        }
        return CharUnicodeInfo.GetUnicodeCategory(codePoint) switch
        {
            UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
                or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter => true,
            UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber => true,
            _ => false,
        };
    }

    private static bool IsPunctuationOrSymbol(int codePoint)
    {
        if (codePoint is >= 0xd800 and <= 0xdfff)
        {
            return false;
        }
        return CharUnicodeInfo.GetUnicodeCategory(codePoint) switch
        {
            UnicodeCategory.ConnectorPunctuation or UnicodeCategory.DashPunctuation or UnicodeCategory.OpenPunctuation
                or UnicodeCategory.ClosePunctuation or UnicodeCategory.InitialQuotePunctuation
                or UnicodeCategory.FinalQuotePunctuation or UnicodeCategory.OtherPunctuation => true,
            UnicodeCategory.MathSymbol or UnicodeCategory.CurrencySymbol or UnicodeCategory.ModifierSymbol
                or UnicodeCategory.OtherSymbol => true,
            _ => false,
        };
    }

    // The code points of a string, as a /u regex reads it: a lone surrogate is a code point of its own
    private static IEnumerable<int> CodePoints(string text)
    {
        var i = 0;
        while (i < text.Length)
        {
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                yield return char.ConvertToUtf32(text[i], text[i + 1]);
                i += 2;
            }
            else
            {
                yield return text[i];
                i++;
            }
        }
    }
}
