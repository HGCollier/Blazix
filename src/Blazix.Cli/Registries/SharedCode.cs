using System.Text.RegularExpressions;

namespace Blazix.Cli.Registries;

/// <summary>The C# and Razor of a registry's items, moved from the author's namespace to the app's.</summary>
internal static partial class SharedCode
{
    public static bool IsCode(string path) => IsRazor(path) || path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

    public static bool IsRazor(string path) => path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase);

    /// <summary>The namespaces the file's code is in: @namespace in a .razor file, namespace in a .cs file.</summary>
    public static IEnumerable<string> DeclaredNamespaces(string path, string source) =>
        (IsRazor(path) ? RazorNamespace : CSharpNamespace).Matches(source).Select(m => m.Groups[1].Value).Distinct();

    /// <summary>
    /// The code with <paramref name="from"/>, and the namespaces under it, renamed to <paramref name="to"/>. A .razor file without
    /// @namespace gets <paramref name="missing"/> (null adds none): Razor would put it in its folder's namespace, where no using looks.
    /// </summary>
    public static string Move(string path, string source, string? from, string to, string? missing)
    {
        // Not Acme.Components.UIKit, or Other.Acme.Components.UI.
        var moved = from is null ? source : Regex.Replace(source, $@"(?<![\w.]){Regex.Escape(from)}(?!\w)", to.Replace("$", "$$"), RegexOptions.None, TimeSpan.FromSeconds(1));
        if (missing is null || !IsRazor(path) || RazorNamespace.IsMatch(moved))
        {
            return moved;
        }
        return $"@namespace {missing}{(moved.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n")}{moved}";
    }

    [GeneratedRegex(@"^@namespace\s+([\w.]+)", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RazorNamespace { get; }

    [GeneratedRegex(@"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CSharpNamespace { get; }
}
