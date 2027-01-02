using System.Globalization;
using static Blazix.Registry.Hue;

namespace Blazix.Registry;

internal static partial class HighlightGrammars
{
    private static void AddJson(Dictionary<string, StateDefinition> states)
    {
        states["json.root"] = State(Plain,
            R("//.*", Comment),
            R(@"/\*", Comment, Next.To("comment")),
            R("""["](?=(?:[^"\\]|\\.)*"\s*:)""", Constant, Next.To("key")),
            R(@"""", Quoted, Next.To("string")),
            R(@"-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?", Constant),
            R(Words("true", "false", "null"), Constant));
        states["json.comment"] = State(Comment, R(@"\*/", Comment, Next.Pop));
        states["json.key"] = LineState(Constant, R(@"\\.", Constant), R(@"""", Constant, Next.Pop));
        states["json.string"] = LineState(Quoted, R(@"\\.", Constant), R(@"""", Quoted, Next.Pop));
    }

    private static void AddYaml(Dictionary<string, StateDefinition> states)
    {
        const string afterIndicator = @"(?<=(?::|^\s*-|^\s*(?:-\s+)+)\s+)";
        states["yaml.root"] = State(Plain,
            R(@"(?<=^|\s)#.*", Comment),
            R(@"(?<=^\s*(?:-\s+)*)(?:true|false|on|off|yes|no|null)(?=\s*:(?:\s|$))", Constant),
            R("""(?<=^\s*(?:-\s+)*)(?!-\s)(?:"[^"]*"|'[^']*'|[^\s#:"'\[\]{},][^#:]*?)(?=\s*:(?:\s|$))""", Tag),
            R(afterIndicator + @"[|>][+-]?\d*(?=\s*(?:#.*)?$)", Keyword,
                Next.To("block", (_, line) => BlockIndent(line).ToString(CultureInfo.InvariantCulture))),
            R("(?:" + afterIndicator + @"|(?<=[\[,]\s*))(?:true|false|null|~|[-+]?(?:\d+(?:\.\d+)?|\.inf|\.nan))(?=\s*(?:[,\]}#]|$))",
                Constant),
            R(@"""", Quoted, Next.To("dq")),
            R("'", Quoted, Next.To("sq")),
            R(afterIndicator + @"[^\s#\[\]{},""'&*!|>][^#]*?(?=\s*(?:#|$))", Quoted),
            R(@"(?<=[\[,]\s*)[^\s#\[\]{},""'][^#\[\]{},]*?(?=\s*[,\]}])", Quoted));
        states["yaml.dq"] = LineState(Quoted, R(@"\\.", Constant), R(@"""", Quoted, Next.Pop));
        states["yaml.sq"] = LineState(Quoted, R("''", Quoted), R("'", Quoted, Next.Pop));

        // A block scalar's lines are indented further than the key or list dash that starts it.
        states["yaml.block"] = new StateDefinition(Quoted, [], AtLineStart: (line, indent) =>
            line.Trim().Length > 0 && Indent(line) <= int.Parse(indent ?? "0", CultureInfo.InvariantCulture)
                ? LineStart.PopBefore
                : LineStart.Stay);
    }

    // The column of a block scalar's key, which can follow list dashes ("- run: |"), or of the last dash in "- |".
    private static int BlockIndent(string line)
    {
        var key = Indent(line);
        var dash = key;
        while (line[key] == '-' && char.IsWhiteSpace(line[key + 1]))
        {
            dash = key;
            key = line.Length - line[(key + 1)..].TrimStart().Length;
        }
        return line[key] is '|' or '>' ? dash : key;
    }

    private static void AddSql(Dictionary<string, StateDefinition> states)
    {
        states["sql.root"] = State(Plain,
            R("--.*", Comment),
            R(@"/\*", Comment, Next.To("comment")),
            R("'(?:[^']|'')*'", Quoted),
            R(@"(?i)(?<=\bcreate\s+(?:or\s+replace\s+)?(?:temp(?:orary)?\s+)?(?:table|view|index|function|procedure|trigger|schema|database|sequence|type)\s+(?:if\s+(?:not\s+)?exists\s+)?)[\w.""`\[\]]+",
                Entity),
            R(@"(?i)\b(?:(?:left|right|inner|outer|full|cross|natural)\s+(?:outer\s+)?join|group\s+by|order\s+by|partition\s+by|insert\s+into|delete\s+from|primary\s+key|foreign\s+key|not\s+null|union\s+all|is\s+not)\b",
                Keyword),
            R("(?i)" + Words("select", "from", "where", "and", "or", "not", "as", "on", "join", "insert", "into", "values", "update",
                "set", "delete", "create", "alter", "drop", "table", "view", "index", "if", "exists", "in", "is", "null", "like", "ilike",
                "between", "case", "when", "then", "else", "end", "distinct", "all", "any", "some", "having", "group", "order", "by",
                "limit", "offset", "asc", "desc", "union", "intersect", "except", "with", "recursive", "returning", "default", "primary",
                "foreign", "key", "references", "unique", "check", "constraint", "cascade", "begin", "commit", "rollback",
                "transaction", "grant", "revoke", "truncate", "top", "fetch", "next", "rows", "only", "over", "partition", "window",
                "replace", "temporary", "temp", "database", "schema", "trigger", "procedure", "function", "return", "returns",
                "declare", "use", "go", "add", "left", "right", "inner", "outer", "full", "cross"), Keyword),
            R("(?i)" + Words("int", "integer", "bigint", "smallint", "tinyint", "decimal", "numeric", "float", "real", "double",
                "precision", "varchar", "char", "nchar", "nvarchar", "text", "ntext", "date", "time", "timestamp", "timestamptz",
                "datetime", "datetime2", "boolean", "bool", "bit", "uuid", "json", "jsonb", "serial", "bigserial", "blob", "binary",
                "varbinary", "money"), Keyword),
            R(@"(\w+)(\.)(\w+|\*)", [Constant, Plain, Constant]),
            R(@"[A-Za-z_]\w*(?=\s*\()", Constant),
            R(@"(?<![\w.])\d+(?:\.\d+)?(?:[eE][+-]?\d+)?", Constant),
            R(@"<>|!=|<=|>=|\|\||::|[=<>+\-*/%]", Keyword));
        states["sql.comment"] = State(Comment, R(@"\*/", Comment, Next.Pop));
    }

    private static void AddBash(Dictionary<string, StateDefinition> states)
    {
        const string command = @"(?<=(?:^|[;&|({!]|\$\(|`|\b(?:then|do|else|elif|time|if|while|until))\s*)";
        const string keywords = "if|then|else|elif|fi|for|while|until|do|done|case|esac|function|select|time|coproc|in";
        states["bash.root"] = State(Plain,
            R("^#!.*", Comment),
            R(@"(?<=^|[\s;|&(])#.*", Comment),
            "quotes",
            R("""(<<-?)\s*(?:'(\w+)'|"(\w+)"|(\w+))""", [Keyword, Quoted, Quoted, Quoted],
                Next.To("heredoc", (groups, _) => groups[2] + groups[3] + groups[4])),
            R(command + @"\b(?:" + keywords + @")\b", Keyword),
            R(@"(?<=\bfor\s+\w+\s+)in\b", Keyword),
            R(@"(?<=\bfunction\s+)[\w-]+", Entity),
            R(@"(?<=\bfor\s+)\w+", Plain),
            R(@"(?<=\b(?:export|local|declare|readonly|typeset)\s+(?:-\w+\s+)*)([A-Za-z_]\w*)(\+?=)", [Plain, Keyword], Next.To("value")),
            R(command + @"([A-Za-z_]\w*)(\+?=)", [Plain, Keyword], Next.To("assigned")),
            R(command + Words("local", "export", "declare", "readonly", "typeset", "unset", "return"), Keyword),
            R(@"(?<=\b(?:export|local|declare|readonly|typeset|unset)\s+(?:-\w+\s+)*)[A-Za-z_]\w*", Plain),
            R(command + @"(?:echo|cd|exit|set|source|printf|read|eval|exec|test|pwd|trap|wait|kill|true|false|alias|unalias|type|hash|umask|getopts|let|ulimit|command|builtin|shift|shopt|pushd|popd|jobs|bg|fg)(?=[\s;|&)]|$)",
                Constant),
            R(command + "(?!(?:" + keywords + """)\b)[^\s|;&()<>"'=$`#\[\]{}][^\s|;&()<>"'`]*""", Entity),
            R(@"(?<=\[\[?\s+(?:[^\]]*\s)?)-(?:[a-zA-Z]|eq|ne|lt|le|gt|ge|nt|ot|ef)(?=\s)", Keyword),
            R(@"(?<=\s)--?[A-Za-z0-9][\w-]*=?", Constant),
            R(@"(?<=\s)\d+(?=[\s;|&)]|$)", Constant),
            R(@"\d*>&\d*|\|\||;;|&>>?|\d?>>?|<<<|<|\||(?<!&)&(?!&)", Keyword),
            R("""[^\s|;&()<>"'`$#=\[\]{}][^\s|;&()<>"'`$]*""", Quoted));
        states["bash.quotes"] = State(Plain,
            R(@"""", Quoted, Next.To("dq")),
            R("'", Quoted, Next.To("sq")),
            R(@"\$\(", Plain, Next.To("subshell")),
            R("`", Plain, Next.To("backtick")),
            R(@"\$\{", Plain, Next.To("brace")),
            R(@"\$\d", Variable),
            R(@"\$[@#?$!*-]", Constant),
            R(@"\$[A-Za-z_]\w*", Plain));
        states["bash.value"] = LineState(Plain, R(@"(?=[\s;|&)])", Plain, Next.Pop), "quotes");
        states["bash.assigned"] = LineState(Quoted, R(@"(?=[\s;|&)])", Plain, Next.Pop), "quotes");
        states["bash.dq"] = State(Quoted,
            R(@"\\.", Constant),
            R(@"""", Quoted, Next.Pop),
            R(@"\$\(", Quoted, Next.To("dqsubshell")),
            R(@"\$\{", Quoted, Next.To("dqbrace")),
            R(@"\$\d", Variable),
            R(@"\$[@#?$!*-]", Constant),
            R(@"\$[A-Za-z_]\w*", Plain));
        states["bash.sq"] = State(Quoted, R("'", Quoted, Next.Pop));
        states["bash.brace"] = State(Plain, R(@"\}", Plain, Next.Pop));
        states["bash.dqbrace"] = State(Plain, R(@"\}", Quoted, Next.Pop));
        states["bash.subshell"] = State(Plain, R(@"\)", Plain, Next.Pop), R(@"\(", Plain, Next.To("subshell")), "root");
        states["bash.dqsubshell"] = State(Plain, R(@"\)", Quoted, Next.Pop), R(@"\(", Plain, Next.To("subshell")), "root");
        states["bash.backtick"] = State(Plain, R("`", Plain, Next.Pop), "root");
        states["bash.heredoc"] = new StateDefinition(Quoted, [], AtLineStart: (line, end) =>
            line.Trim() == end ? LineStart.PopAfter : LineStart.Stay);
    }

    private static void AddPython(Dictionary<string, StateDefinition> states)
    {
        states["py.root"] = State(Plain,
            R("#.*", Comment),
            R(@"(?<=^\s*)@[\w.]+", Entity),
            R("""(?i)(?:\b([rbu]{1,2}|f|rf|fr))?("{3}|''')""", [Keyword, Quoted], Next.To((groups, _) => groups[2] == "'''" ? "tsq" : "tdq")),
            R(@"(?i)\b(f|rf|fr)("")", [Keyword, Quoted], Next.To("fdq")),
            R(@"(?i)\b(f|rf|fr)(')", [Keyword, Quoted], Next.To("fsq")),
            R(@"(?i)\b(r|rb|br)("")", [Keyword, Quoted], Next.To("rdq")),
            R(@"(?i)\b(r|rb|br)(')", [Keyword, Quoted], Next.To("rsq")),
            R(@"(?i)(?:\b([bu]))?("")", [Keyword, Quoted], Next.To("dq")),
            R(@"(?i)(?:\b([bu]))?(')", [Keyword, Quoted], Next.To("sq")),
            R(@"\b(def)(\s+)(__\w+__)", [Keyword, Plain, Constant]),
            R(@"\b(def|class)(\s+)([A-Za-z_]\w*)", [Keyword, Plain, Entity]),
            R(Words("and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del", "elif", "else", "except",
                "finally", "for", "from", "global", "if", "import", "in", "is", "lambda", "nonlocal", "not", "or", "pass", "raise",
                "return", "try", "while", "with", "yield"), Keyword),
            R(@"(?<=\(\s*)(?:self|cls)(?=\s*[,)])", Plain),
            R(Words("True", "False", "None", "self", "cls", "Ellipsis", "NotImplemented"), Constant),
            R(@"\b__\w+__\b", Constant),
            R(Words("abs", "all", "any", "ascii", "bin", "bool", "breakpoint", "bytearray", "bytes", "callable", "chr", "classmethod",
                "compile", "complex", "delattr", "dict", "dir", "divmod", "enumerate", "eval", "exec", "filter", "float", "format",
                "frozenset", "getattr", "globals", "hasattr", "hash", "help", "hex", "id", "input", "int", "isinstance", "issubclass",
                "iter", "len", "list", "locals", "map", "max", "memoryview", "min", "next", "object", "oct", "open", "ord", "pow",
                "print", "property", "range", "repr", "reversed", "round", "set", "setattr", "slice", "sorted", "staticmethod", "str",
                "sum", "super", "tuple", "type", "vars", "zip", "Exception", "BaseException", "ValueError", "TypeError", "KeyError",
                "IndexError", "AttributeError", "RuntimeError", "NotImplementedError", "StopIteration", "OSError", "IOError",
                "FileNotFoundError", "ImportError", "ZeroDivisionError", "AssertionError", "PermissionError", "TimeoutError",
                "KeyboardInterrupt") + @"(?!\s*\[)", Constant),
            R(@"(?<=\bclass\s+\w+\s*\((?:[^()]*,\s*)?)[A-Za-z_][\w.]*(?=\s*[,)])", Entity),
            R(@"(?<!\bdef\s+\w+\s*\([^)]*)(?<=[(,]\s*)[A-Za-z_]\w*(?=\s*=(?!=))", Variable),
            R(@"(?<![\w.])(?:0[xX][\da-fA-F_]+|0[oO][0-7_]+|0[bB][01_]+|(?:\d[\d_]*(?:\.[\d_]*)?|\.\d[\d_]*)(?:[eE][+-]?\d+)?j?)",
                Constant),
            R("->", Plain),
            R(@"\*\*=?|//=?|:=|==|!=|<=|>=|<<=?|>>=?|[+\-*/%@&|^~]=?|[<>=]", Keyword));
        states["py.tdq"] = State(Quoted, R(@"\\.", Constant), R("""["]{3}""", Quoted, Next.Pop));
        states["py.tsq"] = State(Quoted, R(@"\\.", Constant), R("'''", Quoted, Next.Pop));
        states["py.dq"] = LineState(Quoted, R(@"\\.", Constant), R(@"""", Quoted, Next.Pop));
        states["py.sq"] = LineState(Quoted, R(@"\\.", Constant), R("'", Quoted, Next.Pop));
        states["py.rdq"] = LineState(Quoted, R(@"""", Quoted, Next.Pop));
        states["py.rsq"] = LineState(Quoted, R("'", Quoted, Next.Pop));
        states["py.fdq"] = LineState(Quoted, R(@"\\.", Constant), R(@"\{\{|\}\}", Quoted), R(@"\{", Constant, Next.To("hole")),
            R(@"""", Quoted, Next.Pop));
        states["py.fsq"] = LineState(Quoted, R(@"\\.", Constant), R(@"\{\{|\}\}", Quoted), R(@"\{", Constant, Next.To("hole")),
            R("'", Quoted, Next.Pop));
        states["py.hole"] = State(Plain, R(@"\}", Constant, Next.Pop), "root");
    }

    private static void AddDiff(Dictionary<string, StateDefinition> states)
    {
        states["diff.root"] = State(Plain,
            R(@"^diff\b.*", Constant),
            R(@"^(?:---|\*\*\*)(?:\s.*)?$", Deleted),
            R(@"^\+\+\+(?:\s.*)?$", Tag),
            R("^@@.*", Entity),
            R("^[-<].*", Deleted),
            R("^[+>].*", Tag),
            R("^!.*", Variable));
    }
}
