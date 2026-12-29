using System.Text;
using System.Text.RegularExpressions;

namespace Blazix.Cli.Registries;

/// <summary>
/// What add and registryDependencies take: an item of Blazix's own by its name (<c>button</c>), or another registry's by its
/// name in blazix.json (<c>@acme/button</c>), a URL, a JSON file, or a GitHub repository (<c>owner/repo/item#ref</c>). The
/// rules are shadcn's.
/// </summary>
internal abstract partial record ItemAddress
{
    public sealed record BuiltIn(string Name) : ItemAddress
    {
        public override string ToString() => Name;
    }

    /// <param name="Registry">The registry's name in blazix.json, with its @.</param>
    /// <param name="Item">The item's name.</param>
    public sealed record Named(string Registry, string Item) : ItemAddress
    {
        public override string ToString() => $"{Registry}/{Item}";
    }

    public sealed record Url(Uri Address) : ItemAddress
    {
        // Without the user info and the query, which can hold a token: blazix.json is committed.
        public override string ToString() => Address.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
    }

    public sealed record LocalFile(string Path) : ItemAddress
    {
        public override string ToString() => Path.Replace('\\', '/');
    }

    public sealed record GitHub(GitHubSource Source, string Item) : ItemAddress
    {
        public override string ToString() => $"{Source.Owner}/{Source.Repo}/{Item}{(Source.Ref is null ? "" : "#" + Source.Ref)}";
    }

    public static ItemAddress Parse(string text)
    {
        if (text.Contains("://", StringComparison.Ordinal))
        {
            return Uri.TryCreate(text, UriKind.Absolute, out var url) && IsAllowed(url)
                ? new Url(url)
                : throw new CliException($"'{Terminal.Clean(text)}' isn't an https:// URL. Plain http:// works for localhost only: anyone on the network could change what it returns");
        }
        if (text.StartsWith('@'))
        {
            return ParseNamed(text);
        }
        if (text.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return new LocalFile(text);
        }
        var (path, reference) = SplitRef(text);
        var parts = path.Split('/', 3);
        return parts is [var owner, var repo, { Length: > 0 } item] && GitHubSource.IsRepository(owner, repo)
            ? new GitHub(new GitHubSource(owner, repo, reference), item)
            : new BuiltIn(text);
    }

    private static ItemAddress ParseNamed(string text)
    {
        var slash = text.IndexOf('/');
        var (registry, item) = slash < 0 ? (text, "") : (text[..slash], text[(slash + 1)..]);
        // The item's name goes into a URL, so nothing that would change the rest of it.
        if (!NamedRegistry.IsName(registry) || !SharedItem.IsName(item))
        {
            throw new CliException($"'{Terminal.Clean(text)}' isn't an item of a named registry, such as @acme/date-field");
        }
        return registry == NamedRegistry.BuiltIn ? new BuiltIn(item) : new Named(registry, item);
    }

    /// <summary>The part before the <c>#</c>, and the branch, tag or commit after it.</summary>
    public static (string Path, string? Ref) SplitRef(string text)
    {
        var hash = text.IndexOf('#');
        if (hash < 0)
        {
            return (text, null);
        }
        var reference = text[(hash + 1)..];
        return GitRef.IsMatch(reference)
            ? (text[..hash], reference)
            : throw new CliException($"'{Terminal.Clean(text)}': after # comes a branch, a tag or a commit");
    }

    public static bool IsAllowed(Uri url) => url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.IsLoopback);

    [GeneratedRegex(@"^(?!-)(?!.*\.\.)[^\s\p{Cc}\\~^:?*\[]+\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex GitRef { get; }
}

/// <summary>A GitHub repository with a registry.json at its root, at <paramref name="Ref"/> or its default branch.</summary>
internal sealed partial record GitHubSource(string Owner, string Repo, string? Ref)
{
    /// <summary>The repository <c>owner/repo#ref</c> names, or null when it isn't one.</summary>
    public static GitHubSource? Parse(string text)
    {
        var hash = text.IndexOf('#');
        var parts = (hash < 0 ? text : text[..hash]).Split('/');
        return parts is [var owner, var repo] && IsRepository(owner, repo) ? new GitHubSource(owner, repo, ItemAddress.SplitRef(text).Ref) : null;
    }

    public static bool IsRepository(string owner, string repo) => OwnerName.IsMatch(owner) && RepoName.IsMatch(repo) && repo is not ("." or "..");

    public override string ToString() => $"{Owner}/{Repo}{(Ref is null ? "" : "#" + Ref)}";

    [GeneratedRegex(@"^(?!.*--)[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,37}[a-zA-Z0-9])?\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex OwnerName { get; }

    [GeneratedRegex(@"^[a-zA-Z0-9._-]+\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RepoName { get; }
}

/// <summary>Text from someone else's registry, on its way to the terminal.</summary>
internal static class Terminal
{
    /// <summary>The text without control characters, which could move the cursor or rewrite lines already printed. Line breaks stay.</summary>
    public static string Clean(string text) =>
        string.Concat(text.Where(c => c == '\n' || !(char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)));

    /// <summary>
    /// JSON with the characters <see cref="Clean"/> takes out written as escapes, so the code in it reads as what it is. In JSON
    /// they can only be inside text.
    /// </summary>
    public static string Json(string json)
    {
        var text = new StringBuilder(json.Length);
        foreach (var rune in json.EnumerateRunes())
        {
            if (rune.Value != '\n' && (Rune.IsControl(rune) || Rune.GetUnicodeCategory(rune) == System.Globalization.UnicodeCategory.Format))
            {
                foreach (var c in rune.ToString())
                {
                    text.Append(System.Globalization.CultureInfo.InvariantCulture, $"\\u{(int)c:x4}");
                }
            }
            else
            {
                text.Append(rune.ToString());
            }
        }
        return text.ToString();
    }
}
