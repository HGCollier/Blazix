using static Blazix.Registry.Hue;

namespace Blazix.Registry;

internal static partial class HighlightGrammars
{
    private const string Id = @"[A-Za-z_$][\w$]*";

    /// <summary>TypeScript, or with <paramref name="jsx"/> TSX (also used for JavaScript and JSX).</summary>
    private static void AddScript(Dictionary<string, StateDefinition> states, string language, bool jsx)
    {
        Add("root", State(Plain,
            "comments",
            "strings",
            jsx
                ? R(@"(?<=(?:^|[(,=?:{}&|\[]|=>|\breturn|\bdefault)\s*)<(?=[A-Za-z][\w.:-]*(?:\s|/?>|$)|>)", Plain, Next.To("jsxopen"))
                : R("(?!)", Plain),
            R(@"(?<=(?:^|[(,=:\[!&|?{};+\-*%<>~^]|\b(?:return|typeof|case|do|else|in|of|yield|await))\s*)/(?![/*])", Quoted,
                Next.To("regex")),
            R(@"(?<![.$])\bimport\b(?=\s*(?:type\s+)?[\w${*""'])", Keyword, Next.To("import")),
            R(@"(?<![.$])\b(const|let|var)(\s+)(" + Id + @")(?=\s*(?::[^=]+)?=\s*(?:async\s+)?(?:function\b|(?:\([^()]*\)|[\w$]+)\s*(?::[^=]+)?=>))",
                [Keyword, Plain, Entity]),
            R(@"(?<![.$])\b(const)(\s+)(?!enum\b)(" + Id + ")", [Keyword, Plain, Constant]),
            R(@"(?<![.$])\bconst\b(?=\s*[{\[])", Keyword, Next.To("constpattern")),
            R(@"(?<=\bfunction\b\*?\s*)" + Id, Entity),
            R(@"(?<=(?<![.$])\b(?:class|interface|type|enum|namespace)\s+)" + Id + @"(?=\s*(?:[<{=]|\bextends\b|\bimplements\b|$))",
                Entity),
            R(@"(?<=\b(?:extends|implements)\s+(?:[\w$.]+(?:<[^>]*>)?\s*,\s*)*)[\w$.]+", Entity),
            R(@"(?<=\bclass\b[^;=()]*)\{", Plain, Next.To("classbody")),
            R(@"(?<=\binterface\b[^;=()]*)\{", Plain, Next.To("typebody")),
            R(@"(?<=\benum\s+[\w$]+\s*)\{", Plain, Next.To("enumbody")),
            R(@"(?<=\btype\s+[\w$]+\s*(?:<[^>]*>)?\s*)=(?![=>])", Keyword, Next.To("typeline")),
            R(@"(?<=\bfunction\b\*?\s*(?:[\w$]+)?\s*(?:<[^>]*>)?\s*)\(", Plain, Next.To("params")),
            R(@"(?<=\bcatch\s*)\(", Plain, Next.To("params")),
            R(@"(?<=\b(?:class|interface|type|function)\s+[\w$]+\s*)<", Plain, Next.To("typeargs")),
            R(@"\((?=(?:[^()]|\([^()]*\))*\)\s*(?::\s*[^=;]+?)?\s*=>)", Plain, Next.To("params")),
            R(Id + @"(?=\s*=>)", Variable),
            R(@"(?<=[\w$]\s*)<(?=[^<>()=;]*(?:<[^<>()=;]*>[^<>()=;]*)*>\s*\()", Plain, Next.To("typeargs")),
            R(@"(?<=\))\??:(?!:)", Keyword, Next.To("type")),
            R(@"(?<=(?<![.$])\b(?:const|let|var)\s+[\w$]+\s*)[?!]?:(?!:)", Keyword, Next.To("type")),
            R(@"(?<=\.\s*)length\b", Constant),
            R(@"(?<=\b(?:as|satisfies|instanceof)\s+)(?<![{,]\s*[\w$]+\s+as\s+)(?!const\b)" + Id, Entity),
            R(@"(?<=\bnew\s+)[\w$.]+", Entity),
            R("(?<![.$])" + Words("import", "export", "default", "async", "await", "function", "class", "extends", "implements",
                "interface", "enum", "const", "let", "var", "return", "if", "else", "for", "while", "do", "switch", "case", "break",
                "continue", "new", "typeof", "instanceof", "delete", "void", "yield", "throw", "try", "catch", "finally", "private",
                "public", "protected", "static", "constructor", "in", "with", "debugger"), Keyword),
            R(@"(?<![.$])\b(?:type|namespace|module|declare|abstract|readonly|keyof|infer|satisfies|as|of|from|is|asserts|get|set|accessor|override)\b(?=\s+[\w${\[(""'`*])",
                Keyword),
            R(@"(?<![.$])\b(?:true|false|null|undefined|NaN|Infinity|this|super)\b", Constant),
            R(@"\bmodule\b(?=\s*\.)|(?<=\bmodule\.)exports\b|(?<![.$])\b(?:JSON|Math|Reflect|Intl|Atomics)\b(?!\s*\()", Constant),
            R(Id + @"(?=\s*(?:<[^<>()]*(?:<[^<>()]*>[^<>()]*)*>)?\s*(?:\?\.)?\()", Entity),
            "numbers",
            R(@"\?\.(?!\d)", Plain),
            R(@"\.\.\.|=>|\?\?=|\?\?|\|\|=|&&=|===|!==|==|!=|<=|>=|&&|\|\||\+\+|--|\*\*=?|<<=?|>>>?=?|[+\-*/%&|^]=?|[=<>!~?:]",
                Keyword),
            R(@"(?<=(?:[=(,:\[?]|\breturn|\byield)\s*)\{", Plain, Next.To("object")),
            R(@"\{", Plain, Next.To("block"))));

        Add("comments", State(Plain,
            R("//.*", Comment),
            R(@"/\*\*(?!/)", Comment, Next.To("doc")),
            R(@"/\*", Comment, Next.To("comment"))));
        Add("doc", State(Comment,
            R(@"\*/", Comment, Next.Pop),
            R(@"(?<=@(?:param|arg|argument|prop|property|template)\s+(?:\{[^}]*\}\s*)?)\[?[\w$.]+\]?", Plain),
            R(@"@\w+", Keyword)));
        Add("comment", State(Comment, R(@"\*/", Comment, Next.Pop)));

        Add("strings", State(Plain,
            R(@"""", Quoted, Next.To("dq")),
            R("'", Quoted, Next.To("sq")),
            R("`", Quoted, Next.To("template"))));
        Add("dq", LineState(Quoted, R(@"\\.", Constant), R(@"""", Quoted, Next.Pop)));
        Add("sq", LineState(Quoted, R(@"\\.", Constant), R("'", Quoted, Next.Pop)));
        Add("template", State(Quoted, R(@"\\.", Constant), R("`", Quoted, Next.Pop), R(@"\$\{", Quoted, Next.To("templexpr"))));
        Add("templexpr", State(Quoted, R(@"\}", Quoted, Next.Pop), "root", R(Id, Plain)));
        Add("numbers", State(Plain,
            R(@"(?<![\w$.])(?:0[xX][\da-fA-F_]+n?|0[bB][01_]+n?|0[oO][0-7_]+n?|(?:\d[\d_]*(?:\.[\d_]*)?|\.\d[\d_]*)(?:[eE][+-]?\d+)?n?)(?![\w$])",
                Constant)));

        Add("regex", LineState(Pattern,
            R("(/)([dgimsuvy]*)", [Quoted, Keyword], Next.Pop),
            R(@"\\[dDwWsSbBnrtfv0]|\\[pPu]\{[^}]*\}", Constant),
            R(@"\\.", Tag),
            R(@"\[\^?", Pattern, Next.To("regexclass")),
            R(@"[+*?]\??|\{\d+(?:,\d*)?\}\??|[\^$|]", Keyword)));
        Add("regexclass", LineState(Pattern, R(@"\\[dDwWsS]", Constant), R(@"\\.", Tag), R(@"\]", Pattern, Next.Pop)));

        Add("import", State(Plain,
            "comments",
            R("""["][^"]*"|'[^']*'""", Quoted, Next.Pop),
            R(";", Plain, Next.Pop),
            R(Words("type", "typeof", "from", "as"), Keyword),
            R(@"\*", Constant)));

        Add("constpattern", State(Plain, R(@"[{\[]", Plain, Next.Then("cpattern"))));
        Add("cpattern", Destructure("cpattern", Constant));
        Add("ppattern", Destructure("ppattern", Variable));

        Add("params", State(Plain,
            "comments",
            R(@"\)", Plain, Next.Pop),
            R(@"[{\[]", Plain, Next.To("ppattern")),
            R(@"\.\.\.", Keyword),
            R(Words("private", "public", "protected", "readonly", "override"), Keyword),
            R(@"\bthis\b", Constant),
            R(Id + @"(?=\s*\??\s*[:=,)]|\s*$)", Variable),
            R(@"\??:", Keyword, Next.To("type")),
            R("=", Keyword, Next.To("paramdefault")),
            "strings",
            "numbers"));
        Add("paramdefault", State(Plain, R("(?=[,)])", Plain, Next.Pop), R(@"\(", Plain, Next.To("paren")), "root"));
        Add("paren", State(Plain, R(@"\)", Plain, Next.Pop), R(@"\(", Plain, Next.To("paren")), "root"));

        Add("type", LineState(Plain,
            R(@"(?<=:\s*)\{", Plain, Next.To("typebody")),
            R(@"(?=[;,)\]}>{]|=(?!>))", Plain, Next.Pop),
            "typecore"));
        Add("typeline", LineState(Plain, R(@"\{", Plain, Next.To("typebody")), R(";", Plain, Next.Pop), "typecore"));
        Add("typecore", State(Plain,
            "comments",
            "strings",
            "numbers",
            R(@"(?<=\btypeof\s+)[\w$.]+", Plain),
            R(@"(?<=\.)[\w$]+", Entity),
            R(Words("string", "number", "boolean", "any", "unknown", "never", "void", "object", "symbol", "bigint", "undefined", "null",
                "true", "false", "this"), Constant),
            R(Words("typeof", "keyof", "readonly", "infer", "is", "asserts", "extends", "unique", "in", "as"), Keyword),
            R("<", Plain, Next.To("typeargs")),
            R(@"\(", Plain, Next.To("typeparen")),
            R(@"\[(?!\])", Plain, Next.To("typebracket")),
            R("[|&?:]|=>", Keyword),
            R(@"[\w$]+", Entity)));
        Add("typeargs", State(Plain, R(">", Plain, Next.Pop), R(@"\{", Plain, Next.To("typebody")), "typecore"));
        Add("typeparen", State(Plain, R(@"\)", Plain, Next.Pop), R(Id + @"(?=\s*\??:)", Variable), "typecore"));
        Add("typebracket", State(Plain, R(@"\]", Plain, Next.Pop), "typecore"));
        Add("typebody", State(Plain,
            "comments",
            R(@"\}", Plain, Next.Pop),
            R(@"\breadonly\b", Keyword),
            R(Id + @"(?=\s*\??\s*\()", Entity),
            R(Id + @"(?=\s*\??:\s*(?:\([^()]*\)|[\w$]+)\s*=>)", Entity),
            R(Id + @"(?=\s*\??:)", Variable),
            R(@"\??:", Keyword, Next.To("type")),
            R(@"\(", Plain, Next.To("typeparen")),
            R(@"\[", Plain, Next.To("typebracket"))));
        Add("enumbody", State(Plain, "comments", R(@"\}", Plain, Next.Pop), R("=", Keyword), "strings", "numbers", R(Id, Constant)));

        const string modifiers = @"(?:(?:async|static|private|public|protected|readonly|override|abstract|declare|accessor|get|set)\s+)*\*?\s*";
        Add("classbody", State(Plain,
            "comments",
            R(@"\}", Plain, Next.Pop),
            R(@"\bconstructor\b", Keyword),
            R(@"(?<=^\s*" + modifiers + ")#?" + Id + @"(?=\s*(?:<[^>]*>)?\s*\()", Entity),
            R(@"(?<=^\s*" + modifiers + @"(?:constructor|#?[\w$]+)\s*(?:<[^>]*>)?\s*)\(", Plain, Next.To("params")),
            R(@"(?<=^\s*" + modifiers + ")#?" + Id + @"(?=\s*[?!]?\s*(?:[:=;]|$))", Variable),
            R(@"(?<=[\w$#])[?!]?:", Keyword, Next.To("type")),
            R(@"\{", Plain, Next.To("block")),
            "root"));
        Add("block", State(Plain, R(@"\}", Plain, Next.Pop), "root"));
        Add("object", State(Plain,
            R(@"\}", Plain, Next.Pop),
            R("""(?<=(?:^|[{,])\s*(?:[\w$]+|"[^"]*"|'[^']*'|\[[^\]]*\])\s*):""", Plain),
            "root"));

        Add("jsxopen", State(Plain,
            R(@"[a-z][\w.:-]*", Tag, Next.Then("jsxattrs")),
            R(@"[A-Z_$][\w$.]*", Constant, Next.Then("jsxattrs")),
            R(">", Plain, Next.Then("jsxchildren"))));
        Add("jsxattrs", State(Plain,
            "comments",
            R("/>", Plain, Next.Pop),
            R(">", Plain, Next.Then("jsxchildren")),
            R(@"\{", Plain, Next.To("jsxexpr")),
            R(@"[\w$:-]+", Entity),
            R("=", Keyword),
            R("""["][^"]*"|'[^']*'""", Quoted)));
        Add("jsxchildren", State(Plain,
            R("</", Plain, Next.Then("jsxclose")),
            R("<(?=[A-Za-z>])", Plain, Next.To("jsxopen")),
            R(@"\{", Plain, Next.To("jsxexpr")),
            R(@"&(?:[A-Za-z]\w*|#\d+|#[xX][\da-fA-F]+);", Constant)));
        Add("jsxclose", State(Plain, R(@"[a-z][\w.:-]*", Tag), R(@"[A-Z_$][\w$.]*", Constant), R(">", Plain, Next.Pop)));
        Add("jsxexpr", State(Plain, R(@"\}", Plain, Next.Pop), "root"));
        return;

        void Add(string name, StateDefinition state) => states[$"{language}.{name}"] = state;
    }

    /// <summary>A destructuring pattern, whose names get <paramref name="hue"/>.</summary>
    private static StateDefinition Destructure(string self, Hue hue) => State(Plain,
        "comments",
        R(@"[{\[]", Plain, Next.To(self)),
        R(@"[}\]]", Plain, Next.Pop),
        R(@"\.\.\.", Keyword),
        R("(" + Id + @")(\s*)(:)(?!:)", [Plain, Plain, Plain]),
        R("=", Keyword),
        "strings",
        "numbers",
        R(Id, hue));
}
