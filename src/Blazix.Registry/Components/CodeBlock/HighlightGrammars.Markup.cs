using static Blazix.Registry.Hue;

namespace Blazix.Registry;

internal static partial class HighlightGrammars
{
    private static void AddCss(Dictionary<string, StateDefinition> states)
    {
        states["css.root"] = State(Plain,
            "comments",
            R(@"@(?:font-face|page|property|theme|counter-style|font-palette-values|utility)\b", Keyword, Next.To("atdecl")),
            R(@"@[\w-]+", Keyword, Next.To("atrule")),
            "selectors",
            R(@"\{", Plain, Next.To("decls")));
        states["css.comments"] = State(Plain, R(@"/\*", Comment, Next.To("comment")));
        states["css.comment"] = State(Comment, R(@"\*/", Comment, Next.Pop));
        states["css.strings"] = State(Plain, R(@"""", Quoted, Next.To("dq")), R("'", Quoted, Next.To("sq")));
        states["css.dq"] = LineState(Quoted, R(@"\\(?:[\da-fA-F]{1,6}|.)", Constant), R(@"""", Quoted, Next.Pop));
        states["css.sq"] = LineState(Quoted, R(@"\\(?:[\da-fA-F]{1,6}|.)", Constant), R("'", Quoted, Next.Pop));
        states["css.selectors"] = State(Plain,
            R(@"\.-?[_a-zA-Z][\w-]*", Entity),
            R(@"#[\w-]+", Entity),
            R(@"::?[\w-]+", Entity),
            R(@"\[", Plain, Next.To("attribute")),
            R("[>+~]", Keyword),
            R(@"\b(?:from|to)\b(?=\s*[{,])", Entity),
            R(@"(?<![\w-])(?:[a-zA-Z][\w-]*|[*&])", Tag),
            R(@"(?<![\w.-])\d+(?:\.\d+)?%", Entity));
        states["css.attribute"] = State(Plain,
            R(@"\]", Plain, Next.Pop),
            "strings",
            R("[~|^$*]?=", Keyword),
            R(@"[\w-]+", Entity));
        states["css.decls"] = State(Plain,
            "comments",
            R(@"\}", Plain, Next.Pop),
            R(@"@[\w-]+", Keyword, Next.To("atrule")),
            R(@"(?<=^\s*)(?=[^;{}]+\{)", Plain, Next.To("selector")),
            R(@"(--[\w-]+)(\s*)(:)", [Variable, Plain, Plain], Next.To("value")),
            R(@"([\w-]+)(\s*)(:)", [Constant, Plain, Plain], Next.To("value")));
        states["css.selector"] = State(Plain, "comments", R(@"\{", Plain, Next.Then("decls")), "selectors");
        states["css.value"] = State(Plain,
            "comments",
            R(";", Plain, Next.Pop),
            R(@"(?=\})", Plain, Next.Pop),
            R(@"!\s*important\b", Keyword),
            "strings",
            R(@"#[\da-fA-F]{3,8}\b", Constant),
            "numbers",
            R(@"--[\w-]+", Variable),
            R(@"[\w-]+(?=\()", Constant),
            R(@"(?<=\s)[-+*/](?=\s)", Keyword),
            R(@"[a-zA-Z][\w-]*", Constant));
        states["css.numbers"] = State(Plain,
            R(@"(?<![\w-])([+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)(%|[a-zA-Z]+)?", [Constant, Keyword]));
        states["css.atrule"] = State(Plain,
            "comments",
            R(";", Plain, Next.Pop),
            R(@"\{", Plain, Next.Then("nested")),
            "strings",
            R(@"(?<=@keyframes\s+)[\w-]+", Variable),
            R(@"[\w-]+(?=\s*:)", Constant),
            "numbers");
        states["css.atdecl"] = State(Plain, "comments", R(";", Plain, Next.Pop), R(@"\{", Plain, Next.Then("decls")), "strings");
        states["css.nested"] = State(Plain, R(@"\}", Plain, Next.Pop), "root");
    }

    private static void AddHtml(Dictionary<string, StateDefinition> states)
    {
        states["html.root"] = State(Plain,
            R("<!--", Comment, Next.To("comment")),
            R("(<!)([A-Za-z]+)", [Plain, Tag], Next.To("doctype")),
            R(@"(<)(script)(?![\w-])", [Plain, Tag], Next.To("scripttag")),
            R(@"(<)(style)(?![\w-])", [Plain, Tag], Next.To("styletag")),
            R(@"(</?)([A-Za-z][\w.:-]*)", [Plain, Tag], Next.To("tag")),
            "entities");
        states["html.entities"] = State(Plain, R(@"&(?:[A-Za-z]\w*|#\d+|#[xX][\da-fA-F]+);", Constant));
        states["html.comment"] = State(Comment, R("-->", Comment, Next.Pop));
        states["html.doctype"] = State(Plain, R(">", Plain, Next.Pop), R("""["][^"]*["]""", Quoted), R(@"[\w-]+", Entity));
        states["html.attributes"] = State(Plain,
            R(@"(on[\w-]+)(\s*=\s*)("")", [Entity, Plain, Quoted], Next.To("handler")),
            R(@"[^\s""'<>/=]+", Entity),
            R(@"""", Quoted, Next.To("dq")),
            R("'", Quoted, Next.To("sq")));
        states["html.tag"] = State(Plain, R("/?>", Plain, Next.Pop), "attributes");
        states["html.dq"] = State(Quoted, R(@"""", Quoted, Next.Pop), "entities");
        states["html.sq"] = State(Quoted, R("'", Quoted, Next.Pop), "entities");
        states["html.handler"] = State(Quoted, R(@"""", Quoted, Next.Pop), "ts.root");
        states["html.scripttag"] = State(Plain, R("/>", Plain, Next.Pop), R(">", Plain, Next.Then("script")), "attributes");
        states["html.script"] = State(Plain, R(@"(?=</script\b)", Plain, Next.Pop), "ts.root");
        states["html.styletag"] = State(Plain, R("/>", Plain, Next.Pop), R(">", Plain, Next.Then("style")), "attributes");
        states["html.style"] = State(Plain, R(@"(?=</style\b)", Plain, Next.Pop), "css.root");
    }

    private static void AddXml(Dictionary<string, StateDefinition> states)
    {
        states["xml.root"] = State(Plain,
            R("<!--", Comment, Next.To("html.comment")),
            R(@"<!\[CDATA\[", Quoted, Next.To("cdata")),
            R(@"(<\?)([\w-]+)", [Plain, Tag], Next.To("instruction")),
            R("(<!)([A-Za-z]+)", [Plain, Tag], Next.To("html.doctype")),
            R(@"(</?)([\w.:-]+)", [Plain, Tag], Next.To("tag")),
            "html.entities");
        states["xml.cdata"] = State(Quoted, R(@"\]\]>", Quoted, Next.Pop));
        states["xml.attributes"] = State(Plain,
            R(@"[\w.:-]+", Entity),
            R(@"""", Quoted, Next.To("html.dq")),
            R("'", Quoted, Next.To("html.sq")));
        states["xml.instruction"] = State(Plain, R(@"\?>", Plain, Next.Pop), "attributes");
        states["xml.tag"] = State(Plain, R("/?>", Plain, Next.Pop), "attributes");
    }

    private static void AddMarkdown(Dictionary<string, StateDefinition> states)
    {
        states["md.root"] = State(Plain,
            // As in Shiki, one indented further, such as in a list, isn't a fence.
            R(@"^(?: {0,3}|\t)(`{3,}|~{3,})\s*([^\s`]*).*$", Plain, Next.To(Fence, Group(1))),
            R(@"^ {0,3}#{1,6}(?:\s.*)?$", Constant),
            R(@"^ {0,3}(?:(?:-[ \t]*){3,}|(?:\*[ \t]*){3,}|(?:_[ \t]*){3,})$", Constant),
            R(@"^\s*>.*", Tag),
            R(@"^(\s*)([-*+]|\d+[.)])(?=\s)", [Plain, Variable]),
            R("``[^`]+``|`[^`]+`", Constant),
            R("""(!?\[)([^\]]*)(\]\()([^)\s]*)(\s+"[^"]*")?(\))""", [Plain, Quoted, Plain, Plain, Quoted, Plain]),
            R("<!--.*?-->", Comment));

        // A fenced block reads as its language until a closing fence of the same character, at least as long.
        states["md.fence"] = new StateDefinition(Plain, [], AtLineStart: CloseFence);
        foreach (var language in new[] { "ts", "tsx", "css", "html", "xml", "md", "cs", "razor", "ps", "json", "yaml", "sql", "bash", "py", "diff" })
        {
            states[$"md.fence-{language}"] = new StateDefinition(Plain, [$"{language}.root"], AtLineStart: CloseFence);
        }
    }

    private static string Fence(string[] groups, string line) =>
        CodeHighlighter.Resolve(groups[2]) is { } name and not "ansi" ? $"md.fence-{name}" : "md.fence";

    private static LineStart CloseFence(string line, string? fence)
    {
        var text = line.TrimStart();
        if (string.IsNullOrEmpty(fence) || line.Length - text.Length > 3)
        {
            return LineStart.Stay;
        }
        var run = text.Length - text.TrimStart(fence[0]).Length;
        return run >= fence.Length && text[run..].Trim().Length == 0 ? LineStart.PopAfter : LineStart.Stay;
    }
}
