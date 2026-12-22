using static Blazix.Registry.Hue;

namespace Blazix.Registry;

internal static partial class HighlightGrammars
{
    private const string CsId = @"@?[A-Za-z_]\w*";

    private static readonly string[] CsKeywords =
    [
        "abstract", "as", "async", "await", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const",
        "continue", "decimal", "default", "delegate", "do", "double", "dynamic", "else", "enum", "event", "explicit", "extern",
        "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "nameof", "namespace", "new", "nint", "not", "nuint", "object", "operator", "out", "override", "params", "partial",
        "private", "protected", "public", "readonly", "record", "ref", "required", "return", "sbyte", "scoped", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "throw", "try", "typeof", "uint", "ulong",
        "unchecked", "unsafe", "ushort", "using", "var", "virtual", "void", "volatile", "when", "where", "while", "with", "yield",
        "and", "or", "global", "file", "unmanaged", "notnull",
    ];

    // Words a declared name can't follow: the name after them is a value, or they aren't a type.
    private const string NotAfterType =
        @"(?<!\b(?:return|await|in|is|as|new|throw|yield|case|goto|else|out|ref|params|using|nameof|typeof|sizeof|not|and|or|with|when|where|this|base|static|public|private|protected|internal|readonly|const|volatile|override|virtual|abstract|sealed|async|extern|unsafe|partial|required|implicit|explicit|operator|get|set|init|add|remove|event|namespace|class|struct|record|interface|enum|delegate|default|checked|unchecked|fixed|lock|stackalloc|global|file|scoped)\s+)";

    private const string Generic = @"<(?:[\w\s,.?\[\]()]|<(?:[\w\s,.?\[\]()]|<[^<>]*>)*>)*>";

    private static void AddCSharp(Dictionary<string, StateDefinition> states)
    {
        states["cs.root"] = State(Plain,
            "comments",
            R(@"^(\s*#\s*)(region|endregion)\b(.*)", [Plain, Keyword, Quoted]),
            R(@"^(\s*#\s*)([a-z]+)\b", [Plain, Keyword]),
            "strings",
            R(@"(?<=^\s*\[\s*(?:[\w.]+\s*(?:\([^)]*\))?\s*,\s*)*(?:\w+\s*:\s*)?)[A-Za-z_][\w.]*(?=\s*[\](,])", Entity),
            R(@"\b(?:get|set|init|add|remove)\b(?=\s*(?:[;{]|=>))", Keyword),
            R(@"\b(?:this|base)\b(?=\s+@?[A-Za-z_])", Keyword),
            R(@"\b(?:this|base)\b", Constant),
            R(Words(CsKeywords), Keyword),
            R(Words("true", "false", "null"), Constant),
            R(@"(?<=^\s*)_(?=\s*=>)", Constant),
            R(@"(?<=^\s*(?:[A-Za-z_]\w*\.)*)[A-Za-z_]\w*(?=(?:\.[A-Za-z_]\w*)*\s*(?:=>|\bwhen\b))", Entity),
            R(@"(?<=\b(?:namespace|using)\s+(?:static\s+)?(?:\w+\s*=\s*)?(?:\w+\s*\.\s*)*)[A-Za-z_]\w*(?=\s*(?:[.;{]|$))", Entity),
            R(@"(?<=\b(?:class|struct|interface|record)\s+(?:(?:class|struct)\s+)?)[A-Za-z_]\w*", Entity),
            R(@"(?<=\benum\s+)[A-Za-z_]\w*", Entity, Next.To("enumhead")),
            R(@"(?<=\b(?:class|struct|interface|record)\b[^:{;=]*?\s:\s*(?:[\w.]+(?:<[^>]*>)?(?:\([^)]*\))?\s*,\s*)*)[A-Za-z_][\w.]*", Entity),
            R(@"(?<=\bwhere\s+)[A-Za-z_]\w*", Entity),
            "numbers",
            R(@"(?<=\w\s*)<(?=" + Generic[1..] + ")", Plain, Next.To("typeargs")),
            R(CsId + "(?=" + Generic + ")", Entity),
            R(CsId + @"(?=\s*\()", Entity),
            R(@"(?<=\bnew\s+)[A-Za-z_][\w.]*", Entity),
            R(@"\((?=[^()]*\)\s*=>)", Plain, Next.To("lambda")),
            R(CsId + @"(?=\s*=>)", Entity),
            R(@"(?<=(?:[\w\]]|\S>|(?<![?\s])\?)\s+)" + NotAfterType + CsId + @"(?=\s*(?:[=;,)]|=>|\{|$|\bin\b))", Entity),
            R(CsId + @"(?=\??(?:\[[,\s]*\])*\??\s+(?!(?:is|as|in|and|or|not|when|where|with|switch|equals|on|by|into)\b)" + CsId +
              @"\s*(?:[=;,)(<{]|=>|$|\bin\b))", Entity),
            R(@"(?<=\s\?\s[^;]*?\s):(?=\s)", Keyword),
            R(@"\?(?=\.|\[)", Keyword),
            R(@"=>|\?\?=?|==|!=|&&|\|\||\+\+|--|<<=?|>>=?|[+\-*/%&|^]=|[+\-*/%&|^~!]|=|(?<=\s)[<>]=?(?=\s)|(?<=\s)\?(?=\s)", Keyword),
            R(@"\{", Plain, Next.To("block")));

        states["cs.comments"] = State(Plain,
            R("///", Comment, Next.To("doc")),
            R("//.*", Comment),
            R(@"/\*", Comment, Next.To("comment")));
        states["cs.doc"] = LineState(Comment,
            R(@"(</?)([\w:-]+)", [Comment, Tag]),
            R(@"([\w:-]+)(=)", [Entity, Comment]),
            R("""["][^"]*["]""", Quoted));
        states["cs.comment"] = State(Comment, R(@"\*/", Comment, Next.Pop));
        states["cs.strings"] = State(Plain,
            R("""\$+"{3}""", Quoted, Next.To("rawinterp")),
            R("""["]{3}""", Quoted, Next.To("raw")),
            R(@"(?:\$@|@\$)""", Quoted, Next.To("verbatiminterp")),
            R(@"\$""", Quoted, Next.To("interp")),
            R(@"@""", Quoted, Next.To("verbatim")),
            R(@"""", Quoted, Next.To("dq")),
            R(@"'(?:[^'\\]|\\.)+'", Quoted));
        states["cs.dq"] = LineState(Quoted, R(@"\\.", Constant), R(@"""", Quoted, Next.Pop));
        states["cs.verbatim"] = State(Quoted, R("""["]{2}""", Quoted), R(@"""", Quoted, Next.Pop));
        states["cs.interp"] = LineState(Quoted, R(@"\\.", Constant), R(@"\{\{|\}\}", Quoted), R(@"\{", Quoted, Next.To("hole")),
            R(@"""", Quoted, Next.Pop));
        states["cs.verbatiminterp"] = State(Quoted, R("""["]{2}|\{\{|\}\}""", Quoted), R(@"\{", Quoted, Next.To("hole")),
            R(@"""", Quoted, Next.Pop));
        states["cs.raw"] = State(Quoted, R("""["]{3}""", Quoted, Next.Pop));
        states["cs.rawinterp"] = State(Quoted, R("""["]{3}""", Quoted, Next.Pop), R(@"\{", Quoted, Next.To("hole")));
        states["cs.hole"] = State(Plain,
            R(@"\}", Quoted, Next.Pop),
            R(@"(:)([^{}""]*)(?=\})", [Keyword, Plain]),
            "root");
        states["cs.numbers"] = State(Plain,
            R(@"(?<![\w.])(?:0[xX][\da-fA-F_]+|0[bB][01_]+|(?:\d[\d_]*(?:\.\d[\d_]*)?|\.\d[\d_]*)(?:[eE][+-]?\d+)?)(?:[uU][lL]?|[lL][uU]?|[fFdDmM])?(?!\w)",
                Constant));
        states["cs.typeargs"] = State(Plain,
            R(">", Plain, Next.Pop),
            R("<", Plain, Next.To("typeargs")),
            R(Words(CsKeywords), Keyword),
            R(@"[A-Za-z_]\w*", Entity));
        states["cs.lambda"] = State(Plain, R(@"\)", Plain, Next.Pop), R(CsId + @"(?=\s*[,)])", Entity), "root");
        states["cs.enumhead"] = State(Plain, R(@"\{", Plain, Next.Then("enumbody")), R(";", Plain, Next.Pop), "root");
        states["cs.enumbody"] = State(Plain,
            "comments",
            R(@"\}", Plain, Next.Pop),
            R(@"(?<=\[\s*)[\w.]+", Entity),
            R("=", Keyword),
            "numbers",
            R(@"[A-Za-z_]\w*", Entity));
        states["cs.block"] = State(Plain, R(@"\}", Plain, Next.Pop), "root");
        states["cs.paren"] = State(Plain, R(@"\)", Plain, Next.Pop), R(@"\(", Plain, Next.To("paren")), "root");
        states["cs.bracket"] = State(Plain, R(@"\]", Plain, Next.Pop), R(@"\[", Plain, Next.To("bracket")), "root");
    }

    private static void AddRazor(Dictionary<string, StateDefinition> states)
    {
        states["razor.root"] = State(Plain,
            R(@"@\*", Keyword, Next.To("comment")),
            R("@@", Plain),
            R(@"^\s*@(?:page|layout|inherits|implements|inject|using|namespace|typeparam|attribute|rendermode|preservewhitespace|model|addTagHelper|removeTagHelper|tagHelperPrefix)\b",
                Keyword, Next.To("directive")),
            R(@"(?<![\w@])@(?:code|functions)\b", Keyword, Next.To("codehead")),
            R(@"(?<![\w@])@(?:if|foreach|for|while|switch|lock|using|do|try)\b", Keyword, Next.To("control")),
            R(@"(?<=^\s*\}?\s*)\b(?:else(?:\s+if)?|catch|finally)\b", Keyword, Next.To("control")),
            R(@"(?<![\w@])@\(", Keyword, Next.To("explicit")),
            R(@"(?<![\w@])@\{", Keyword, Next.To("codeblock")),
            R(@"(?<![\w@])@(?=[A-Za-z_])", Keyword, Next.To("implicit")),
            R("<!--", Comment, Next.To("html.comment")),
            R(@"(<)(script)(?![\w-])", [Plain, Tag], Next.To("html.scripttag")),
            R(@"(<)(style)(?![\w-])", [Plain, Tag], Next.To("html.styletag")),
            R(@"(</?)([A-Za-z][\w.:-]*)", [Plain, Tag], Next.To("tag")),
            "html.entities");
        states["razor.comment"] = State(Comment, R(@"\*@", Keyword, Next.Pop));
        states["razor.directive"] = LineState(Plain,
            R("""["][^"]*["]""", Quoted),
            R(Words("static", "where", "class", "struct", "notnull", "unmanaged", "new"), Keyword),
            R(@"[A-Za-z_]\w*", Entity));
        states["razor.codehead"] = State(Plain, R(@"\{", Keyword, Next.Then("codeblock")));
        states["razor.codeblock"] = State(Plain, R(@"\}", Keyword, Next.Pop), "cs.root");
        states["razor.control"] = State(Plain, R(@"\(", Plain, Next.To("cs.paren")), R(@"\{", Plain, Next.Then("body")), "cs.root");

        // A block's body is C#, but a line that starts with a tag or a transition is markup.
        states["razor.body"] = State(Plain,
            R(@"\}", Plain, Next.Pop),
            R(@"(?<=^\s*)(?=<[A-Za-z/!]|@)", Plain, Next.To("markup")),
            R(@"\{", Plain, Next.To("body")),
            "cs.root");
        states["razor.markup"] = LineState(Plain, "root");
        states["razor.explicit"] = State(Plain, R(@"\)", Keyword, Next.Pop), R(@"\(", Plain, Next.To("cs.paren")), "cs.root");
        states["razor.implicit"] = LineState(Plain,
            R(@"(\.?)([A-Za-z_]\w*)(?=\()", [Plain, Entity]),
            R(@"\.?[A-Za-z_]\w*", Plain),
            R(@"\(", Plain, Next.To("cs.paren")),
            R(@"\[", Plain, Next.To("cs.bracket")),
            R(@"(?=[\s\S])", Plain, Next.Pop));
        states["razor.tag"] = State(Plain,
            R("/?>", Plain, Next.Pop),
            R(@"@\(", Keyword, Next.To("explicit")),
            R(@"@?[\w:.-]+", Entity),
            R(@"""", Quoted, Next.To("dq")),
            R("'", Quoted, Next.To("sq")));
        states["razor.dq"] = State(Quoted, R(@"""", Quoted, Next.Pop), "transitions", "html.entities");
        states["razor.sq"] = State(Quoted, R("'", Quoted, Next.Pop), "transitions", "html.entities");
        states["razor.transitions"] = State(Plain,
            R(@"(?<![\w@])@\(", Keyword, Next.To("explicit")),
            R(@"(?<![\w@])@(?=[A-Za-z_])", Keyword, Next.To("implicit")));
    }

    private static void AddPowerShell(Dictionary<string, StateDefinition> states)
    {
        states["ps.root"] = State(Plain,
            R("<#", Comment, Next.To("comment")),
            R("#.*", Comment),
            R(@"@""\s*$", Quoted, Next.To("heredq")),
            R(@"@'\s*$", Quoted, Next.To("heresq")),
            R(@"""", Quoted, Next.To("dq")),
            R("'", Quoted, Next.To("sq")),
            R(@"(?<=\bfunction\s+)[\w-]+", Entity),
            R(@"(\[)([A-Za-z][\w.]*(?:\[\])?)(\])", [Plain, Keyword, Plain]),
            "variables",
            R("[$@](?=[({])", Keyword),
            R("(?i)(?<!-)" + Words("param", "begin", "process", "end", "if", "elseif", "else", "foreach", "for", "while", "do", "until",
                "switch", "return", "break", "continue", "try", "catch", "finally", "throw", "trap", "function", "filter", "class",
                "enum", "using", "exit", "in", "data", "dynamicparam", "workflow", "hidden", "static"), Keyword),
            R(@"(?i)-(?:not|and|or|xor|band|bor|bxor|bnot|[ic]?(?:eq|ne|gt|ge|lt|le|like|notlike|match|notmatch|contains|notcontains|in|notin|replace|split)|join|is|isnot|as|f)\b",
                Keyword),
            R(@"(?<![-\w])[A-Za-z]+-[A-Za-z]\w*\b", Constant),
            R(@"(?<![\w.$])(\d+(?:\.\d+)?)((?i:kb|mb|gb|tb|pb)\b)?", [Constant, Keyword]),
            R(@"[+\-*/%]=|==|[=|,*/+%!-]", Keyword));
        states["ps.variables"] = State(Plain,
            R(@"(?i)\$(?:_|true|false|null|args|input|PSItem|this|PSScriptRoot|PSCommandPath|PSBoundParameters|MyInvocation|Host|HOME|PWD|LASTEXITCODE|Error|\w*Preference)\b",
                Constant),
            R(@"(\$)(env:)(\w+)", [Plain, Constant, Plain]),
            R(@"\$(?:\w+:)?\w+|\$\{[^}]*\}", Plain));
        states["ps.comment"] = State(Comment, R("#>", Comment, Next.Pop));
        states["ps.dq"] = State(Quoted,
            R("`.", Constant),
            R("""["]{2}""", Quoted),
            R(@"""", Quoted, Next.Pop),
            R(@"(\$)(\()", [Keyword, Quoted], Next.To("subexpression")),
            R(@"\$(?:\w+:)?\w+", Plain));
        states["ps.sq"] = State(Quoted, R("''", Quoted), R("'", Quoted, Next.Pop));
        states["ps.subexpression"] = State(Plain, R(@"\)", Quoted, Next.Pop), "root");
        states["ps.heredq"] = new StateDefinition(Quoted, [R(@"\$(?:\w+:)?\w+", Plain)], AtLineStart: (line, _) =>
            line.StartsWith("\"@", StringComparison.Ordinal) ? LineStart.PopAfter : LineStart.Stay);
        states["ps.heresq"] = new StateDefinition(Quoted, [], AtLineStart: (line, _) =>
            line.StartsWith("'@", StringComparison.Ordinal) ? LineStart.PopAfter : LineStart.Stay);
    }
}
