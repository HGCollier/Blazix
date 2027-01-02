// Ported to C# from remend, part of Streamdown (commit 825735d, after 1.5.1): https://github.com/vercel/streamdown/tree/main/packages/remend
// Copyright 2023 Vercel, Inc. Licensed under the Apache License, Version 2.0: http://www.apache.org/licenses/LICENSE-2.0

namespace Blazix.Registry;

/// <summary>How <see cref="Remend.Heal"/> completes a link whose URL hasn't arrived.</summary>
public enum RemendLinkMode
{
    /// <summary>Keeps the link, with a placeholder URL until the real one streams in.</summary>
    Protocol,

    /// <summary>Shows only the link's text.</summary>
    TextOnly,
}

/// <summary>A step of your own, run with remend's handlers in order of <paramref name="Priority"/>.</summary>
/// <param name="Handle">Takes the text, and returns it healed.</param>
/// <param name="Priority">Lower runs first. remend's own handlers run at 0 to 75.</param>
public sealed record RemendHandler(Func<string, string> Handle, int Priority = 100);

/// <summary>Which completions <see cref="Remend.Heal"/> makes. Every one is on but <see cref="InlineKatex"/>.</summary>
/// <param name="Bold"><c>**text</c> becomes <c>**text**</c>.</param>
/// <param name="BoldItalic"><c>***text</c> becomes <c>***text***</c>.</param>
/// <param name="ComparisonOperators">
/// A <c>&gt;</c> that's a comparison in a list item, like <c>- &gt; 25</c>, is escaped, so it doesn't start a quote.
/// </param>
/// <param name="HtmlTags">An HTML tag still streaming at the end, like <c>text &lt;custom</c>, is dropped.</param>
/// <param name="Images">
/// An image whose source is still streaming gets a placeholder source. As in remend, one step completes links and images:
/// to turn it off, set both this and <paramref name="Links"/> to false.
/// </param>
/// <param name="InlineCode"><c>`code</c> becomes <c>`code`</c>.</param>
/// <param name="InlineKatex">
/// <c>$equation</c> becomes <c>$equation$</c>. Off by default: a lone <c>$</c> is more often money.
/// </param>
/// <param name="Italic"><c>*text</c> or <c>_text</c> becomes <c>*text*</c> or <c>_text_</c>.</param>
/// <param name="Katex"><c>$$equation</c> becomes <c>$$equation$$</c>.</param>
/// <param name="LinkMode">How a link whose URL hasn't arrived is completed.</param>
/// <param name="Links">
/// A link whose URL is still streaming gets a placeholder URL. Set both this and <paramref name="Images"/> to false to turn
/// it off.
/// </param>
/// <param name="SetextHeadings">
/// A last line of one or two <c>-</c> or <c>=</c> under text doesn't turn that text into a heading while it streams.
/// </param>
/// <param name="SingleTilde">
/// A single <c>~</c> between word characters, like <c>20~25</c>, is escaped, so it isn't strikethrough.
/// </param>
/// <param name="Strikethrough"><c>~~text</c> becomes <c>~~text~~</c>.</param>
/// <param name="Handlers">Steps of your own, run with the built-in ones. None by default.</param>
public sealed record RemendOptions(
    bool Bold = true,
    bool BoldItalic = true,
    bool ComparisonOperators = true,
    bool HtmlTags = true,
    bool Images = true,
    bool InlineCode = true,
    bool InlineKatex = false,
    bool Italic = true,
    bool Katex = true,
    RemendLinkMode LinkMode = RemendLinkMode.Protocol,
    bool Links = true,
    bool SetextHeadings = true,
    bool SingleTilde = true,
    bool Strikethrough = true,
    IReadOnlyList<RemendHandler>? Handlers = null);

/// <summary>
/// Heals Markdown that's still streaming: closes the emphasis, inline code, links and math it leaves open, and hides
/// what would otherwise flash as raw syntax, so a reply renders as it will once it's done. A C# port of Streamdown's
/// remend at commit 825735d, after 1.5.1 (Apache-2.0, Vercel).
/// </summary>
public static class Remend
{
    private static readonly RemendOptions Defaults = new();

    /// <summary>
    /// The text, healed. Text that's complete comes back as it is, unless it looks unfinished: a &lt; before a letter with no
    /// &gt; after it reads as an HTML tag still streaming, and everything from there is dropped (see HtmlTags).
    /// </summary>
    public static string Heal(string text, RemendOptions? options = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }
        // A trailing space goes, unless it's a hard break's two
        var result = text.EndsWith(' ') && !text.EndsWith("  ", StringComparison.Ordinal) ? text[..^1] : text;
        var steps = Steps(options ?? Defaults);
        try
        {
            if (!IsTrailingEscape(result))
            {
                return Run(steps, result);
            }
            // A trailing backslash escapes what follows it, so a closer after it would render as text. Heal with the
            // backslash escaped, which keeps it literal without changing how the markers before it flank.
            var escaped = result + "\\";
            var healed = Run(steps, escaped);
            return string.Equals(healed, escaped, StringComparison.Ordinal) ? result : healed;
        }
        finally
        {
            RemendScan.ClearCache();
        }
    }

    private sealed record Step(int Priority, Func<string, string> Handle, Func<string, bool>? StopsWhen);

    private static List<Step> Steps(RemendOptions options)
    {
        var flags = new RemendEmphasis.Flags(options.Bold, options.BoldItalic, options.InlineCode, options.InlineKatex,
            options.Italic, options.Strikethrough);
        var steps = new List<Step>();
        if (options.SingleTilde)
        {
            steps.Add(new Step(0, RemendHandlers.HandleSingleTildeEscape, null));
        }
        if (options.ComparisonOperators)
        {
            steps.Add(new Step(5, RemendHandlers.HandleComparisonOperators, null));
        }
        if (options.HtmlTags)
        {
            steps.Add(new Step(10, RemendHandlers.HandleIncompleteHtmlTag, null));
        }
        if (options.SetextHeadings)
        {
            steps.Add(new Step(15, RemendHandlers.HandleIncompleteSetextHeading, null));
        }
        // One handler completes both links and images
        if (options.Links || options.Images)
        {
            // With a placeholder at the end, the link took the text that's left, so nothing else runs
            steps.Add(new Step(20, text => RemendLinks.HandleIncompleteLinksAndImages(text, options.LinkMode, flags.InlineCode),
                options.LinkMode == RemendLinkMode.Protocol ? RemendLinks.EndsWithPlaceholder : null));
        }
        if (flags.Bold || flags.BoldItalic || flags.Italic || flags.Strikethrough)
        {
            steps.Add(new Step(30, text => RemendEmphasis.HandleIncompleteEmphasis(text, flags), null));
        }
        if (options.InlineCode)
        {
            steps.Add(new Step(50, RemendHandlers.HandleIncompleteInlineCode, null));
        }
        if (options.Katex)
        {
            steps.Add(new Step(70, RemendHandlers.HandleIncompleteBlockKatex, null));
        }
        if (options.InlineKatex)
        {
            steps.Add(new Step(75, RemendHandlers.HandleIncompleteInlineKatex, null));
        }
        steps.AddRange((options.Handlers ?? []).Select(handler => new Step(handler.Priority, handler.Handle, null)));
        // A stable sort: a handler of your own runs after a built-in one of the same priority
        return [.. steps.OrderBy(step => step.Priority)];
    }

    private static string Run(List<Step> steps, string input)
    {
        var output = input;
        foreach (var step in steps)
        {
            output = step.Handle(output);
            if (step.StopsWhen?.Invoke(output) == true)
            {
                return output;
            }
        }
        // A handler that drops a trailing fragment can expose a trailing space, which goes as the input's did, so
        // healed text heals to itself
        return output.EndsWith(' ') && !output.EndsWith("  ", StringComparison.Ordinal) ? output[..^1] : output;
    }

    // Whether the text ends with an unescaped backslash in prose
    private static bool IsTrailingEscape(string text)
    {
        var last = text.Length - 1;
        if (RemendText.At(text, last) != '\\' || RemendScan.IsEscaped(text, last))
        {
            return false;
        }
        var scan = RemendScan.Get(text);
        return scan.Regions[last] == RemendScan.Prose && !scan.InMathAt(last);
    }
}
