using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blazix.Cli.Registries;

/// <summary>
/// An item's <c>cssVars</c> and <c>css</c>, as Tailwind 4 CSS. They go into Styles/registry.css, a section for each item, which app.css
/// imports after theme.css: apply rewrites theme.css, so they'd be lost there. Only a theme's values for variables theme.css
/// already has go into it, as a preset's do.
/// </summary>
internal static partial class SharedCss
{
    public const string File = "Styles/registry.css";

    private const string Header = "/* CSS of the items you've added from other registries, a section for each. It's yours to edit: add --overwrite rewrites an item's section. */\n";

    private static readonly string[] Modes = ["theme", "light", "dark"];

    /// <param name="Imports">Lines for app.css, where Tailwind needs them before any rule: @import and @plugin.</param>
    /// <param name="Layers">Lines for the top of app.css: the order of the item's own cascade layers.</param>
    /// <param name="Rules">Everything else.</param>
    public sealed record Sheet(List<string> Imports, List<string> Layers, string Rules);

    /// <summary>Reports what in an item's <c>cssVars</c> and <c>css</c> can't be written as CSS.</summary>
    public static void Check(JsonObject? cssVars, JsonObject? css, Action<string, string?> fail)
    {
        foreach (var (mode, values) in cssVars ?? [])
        {
            if (!Modes.Contains(mode))
            {
                fail($"cssVars has no \"{mode}\"", "Use theme, light and dark.");
            }
            else if (values is not JsonObject variables || variables.Any(v => v.Value?.GetValueKind() != JsonValueKind.String || !VariableName.IsMatch(v.Key)))
            {
                fail($"cssVars.{mode} isn't a list of variables and their values", "Write each as \"brand\": \"oklch(0.7 0.1 200)\".");
            }
        }
        foreach (var (selector, value) in css ?? [])
        {
            if (!IsRule(value))
            {
                fail($"css: \"{selector}\" isn't a rule", "A rule is an object of properties and rules, {} for one without a body.");
            }
        }
    }

    private static bool IsRule(JsonNode? value) => value switch
    {
        JsonObject body => body.All(child => IsRule(child.Value)),
        JsonArray list => list.All(entry => entry is JsonObject ? IsRule(entry) : entry?.GetValueKind() == JsonValueKind.String),
        _ => value?.GetValueKind() == JsonValueKind.String,
    };

    /// <param name="cssVars">The item's cssVars.</param>
    /// <param name="css">The item's <c>css</c>.</param>
    /// <param name="skip">Whether the theme has the variable (its name, and :root, .dark or @theme) already, so it isn't written.</param>
    public static Sheet Write(JsonObject? cssVars, JsonObject? css, Func<string, string, bool> skip)
    {
        var theme = new List<string>();
        var rules = new StringBuilder();
        foreach (var (name, value) in Variables(cssVars, "theme").Where(v => !skip(v.Name, "@theme")))
        {
            theme.Add($"--{name}: {value};");
        }
        foreach (var (mode, selector) in new[] { ("light", ":root"), ("dark", ".dark") })
        {
            var variables = Variables(cssVars, mode).Where(v => !skip(v.Name, selector)).ToList();
            // As shadcn's: a color is a Tailwind color too, bg-brand.
            theme.AddRange(variables.Where(v => IsColor(v.Value) && !skip("color-" + v.Name, "@theme")).Select(v => $"--color-{v.Name}: var(--{v.Name});"));
            if (variables.Count > 0)
            {
                rules.Append($"{selector} {{\n{string.Concat(variables.Select(v => $"  --{v.Name}: {v.Value};\n"))}}}\n\n");
            }
        }

        var imports = new List<string>();
        var layers = new List<string>();
        foreach (var (selector, value) in css ?? [])
        {
            var empty = value is JsonObject { Count: 0 };
            if (selector.StartsWith("@import", StringComparison.Ordinal))
            {
                imports.Add(selector.TrimEnd(';') + ";");
            }
            else if (selector.StartsWith("@plugin", StringComparison.Ordinal) && empty)
            {
                var plugin = selector["@plugin".Length..].Trim().Trim('"', '\'');
                imports.Add($"@plugin \"{plugin}\";");
            }
            else if (selector.StartsWith("@layer", StringComparison.Ordinal) && empty)
            {
                layers.Add(selector + ";");
            }
            else if (selector.StartsWith("@keyframes", StringComparison.Ordinal))
            {
                var keyframes = new StringBuilder();
                Append(keyframes, selector, value, 0);
                // One entry, since only whole entries are written once: its lines repeat each other's braces.
                theme.Add(keyframes.ToString().TrimEnd().Replace("\n", "\n  ", StringComparison.Ordinal));
            }
            else
            {
                Append(rules, selector, value, 0);
                rules.Append('\n');
            }
        }
        var tokens = theme.Count == 0 ? "" : $"@theme inline {{\n{string.Concat(theme.Distinct().Select(line => $"  {line}\n"))}}}\n\n";
        return new Sheet(imports, layers, (tokens + rules).TrimEnd());
    }

    /// <summary>The variables of a mode, without their dashes, and with shadcn's older bare HSL channels as colors.</summary>
    public static IEnumerable<(string Name, string Value)> Variables(JsonObject? cssVars, string mode) =>
        (cssVars?[mode] as JsonObject ?? []).Select(v => (v.Key.TrimStart('-'), HslChannels.IsMatch((string)v.Value!) ? $"hsl({(string)v.Value!})" : (string)v.Value!));

    private static bool IsColor(string value) =>
        value.StartsWith('#') || value.Contains("--color-", StringComparison.Ordinal)
        || Array.Exists(["hsl", "rgb", "oklch", "oklab", "lab(", "lch(", "color("], f => value.StartsWith(f, StringComparison.OrdinalIgnoreCase));

    private static void Append(StringBuilder text, string key, JsonNode? value, int depth)
    {
        var indent = new string(' ', depth * 2);
        switch (value)
        {
            case JsonArray list:
                foreach (var entry in list)
                {
                    Append(text, key, entry, depth);
                }
                break;
            case JsonObject { Count: 0 }:
                text.Append($"{indent}{key}{(key.StartsWith('@') ? ";" : " {}")}\n");
                break;
            case JsonObject body:
                text.Append($"{indent}{key} {{\n");
                foreach (var (name, child) in body)
                {
                    Append(text, name, child, depth + 1);
                }
                text.Append($"{indent}}}\n");
                break;
            default:
                text.Append(key.StartsWith('@') ? $"{indent}{key} {(string)value!};\n" : $"{indent}{key}: {(string)value!};\n");
                break;
        }
    }

    /// <summary>
    /// Styles/registry.css with the item's section: added at the end, or written again in its place when
    /// <paramref name="overwrite"/>. Null when it's there already and stays.
    /// </summary>
    public static string? WithSection(string? sheet, string item, string rules, bool overwrite)
    {
        var name = item.Replace("*/", "* /", StringComparison.Ordinal);
        var start = $"/* blazix: {name} */";
        var section = $"{start}\n{rules}\n/* blazix: end */\n";
        sheet = (sheet ?? Header).ReplaceLineEndings("\n");
        var from = sheet.IndexOf(start, StringComparison.Ordinal);
        if (from < 0)
        {
            return $"{sheet.TrimEnd()}\n\n{section}";
        }
        if (!overwrite)
        {
            return null;
        }
        const string endMark = "/* blazix: end */";
        // Up to its end, or the next section when someone deleted that.
        var end = sheet.IndexOf("/* blazix: ", from + start.Length, StringComparison.Ordinal);
        var after = end < 0 ? "" : sheet[end..].Trim();
        after = after.StartsWith(endMark, StringComparison.Ordinal) ? after[endMark.Length..].TrimStart() : after;
        return $"{sheet[..from].TrimEnd()}\n\n{section}{(after.Length == 0 ? "" : $"\n{after}\n")}";
    }

    /// <summary>
    /// app.css importing registry.css, with an item's own @import, @plugin and @layer lines, each once. Imports go after the last
    /// one, since CSS ignores an @import after a rule, and layers first, so they rank below Tailwind's.
    /// </summary>
    public static string WithImports(string appCss, IEnumerable<string> imports, IEnumerable<string> layers)
    {
        var newline = appCss.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = appCss.ReplaceLineEndings("\n").Split('\n').ToList();
        foreach (var import in imports.Prepend("@import \"./registry.css\";").Where(line => !lines.Contains(line)).ToList())
        {
            // Plugins after every import; an import before the plugins.
            var after = lines.FindLastIndex(line => line.StartsWith("@import", StringComparison.Ordinal)
                || (import.StartsWith("@plugin", StringComparison.Ordinal) && line.StartsWith("@plugin", StringComparison.Ordinal)));
            lines.Insert(after + 1, import);
        }
        lines.InsertRange(0, [.. layers.Where(line => !lines.Contains(line))]);
        return string.Join(newline, lines);
    }

    [GeneratedRegex(@"^-{0,2}[a-zA-Z0-9_][\w-]*\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex VariableName { get; }

    [GeneratedRegex(@"^\s*[\d.]+(?:deg)?\s+[\d.]+%\s+[\d.]+%\s*\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HslChannels { get; }
}
