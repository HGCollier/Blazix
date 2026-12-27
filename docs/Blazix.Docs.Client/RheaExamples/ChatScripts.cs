using System.Text.RegularExpressions;
using Blazix.Helpers;

namespace Blazix.Docs.RheaExamples;

/// <summary>What several of the chat examples share.</summary>
internal static partial class ChatScripts
{
    /// <summary>The conversation the message scroller's demo, streaming and previous-context examples share.</summary>
    public static ScriptedChat ScrollBehavior { get; } = new ScriptedChat()
        .User("I'm building a chat for our app and the scroll behavior is driving me nuts. Every time the AI streams a reply, the whole thread jumps around.")
        .Sleep(1000)
        .Assistant("That's the classic streaming scroll problem. Wrap your message list in `MessageScroller` and turn on `autoScroll` — the viewport pins to the bottom as tokens arrive, so users always see the latest text land in place.\n\nThe important part: it only auto-scrolls while the reader is already at the bottom. The moment they scroll up to read something earlier, auto-scroll backs off and their position is preserved. You get smooth streaming without fighting the user's intent.")
        .User("Okay, but when someone sends a new message the view still feels jarring — like the whole conversation reloads from the top.")
        .Sleep(1000)
        .Assistant("MessageScrollerItem fixes that with turn anchoring. Set `scrollAnchor` on the turn that should settle near the top instead of blindly snapping to the document bottom.\n\nIt also leaves a small peek of the previous exchange visible above the anchor, so context isn't lost. The reply starts in view without that disorienting jump you get from a plain overflow container.")
        .User("And if they've scrolled up to re-read an older answer? I don't want to yank them back down.")
        .Sleep(1000)
        .Assistant("You won't. Auto-scroll only runs when the viewport is already pinned to the bottom, so scrolling up is a deliberate opt-out — their place in the thread stays put even as new tokens keep arriving below.\n\nWhen there is content they haven't seen yet, `MessageScrollerButton` appears at the bottom of the viewport. One tap jumps them back to the newest message and re-engages auto-scroll. Same pattern as Slack or iMessage: quiet when you're caught up, helpful when you're not.")
        .User("Last one — does this work with assistive tech?")
        .Sleep(1000)
        .Assistant("`MessageScrollerContent` sets `role=\"log\"` and `aria-relevant=\"additions\"` by default, so screen readers announce new messages as they stream in.\n\nThe scroll button is a real `<button>` with an sr-only label, and it's removed from the tab order when you're already at the bottom — no ghost focus stops.");

    /// <summary>The paragraphs of a message, as the examples render them.</summary>
    public static IEnumerable<string> Paragraphs(string text) =>
        ParagraphBreak().Split(text).Select(p => p.Trim()).Where(p => p.Length > 0);

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex ParagraphBreak();
}
