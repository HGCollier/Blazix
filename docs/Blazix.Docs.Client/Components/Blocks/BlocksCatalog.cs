using Blazix.Docs.Components.Docs;

namespace Blazix.Docs.Components.Blocks;

/// <summary>A tab on the blocks page: its path segment ("login") and its name. A hidden one has a page but no tab.</summary>
internal sealed record BlockCategory(string Slug, string Name, bool Hidden = false);

/// <summary>A file of a block as <c>blazix add</c> writes it into an app: where it goes, and its source there.</summary>
internal sealed record BlockFile(string Target, string Source);

/// <summary>The blocks page's blocks (src/Blazix.Registry/registry.json's items of type "block") and categories.</summary>
internal static class BlocksCatalog
{
    /// <summary>shadcn's (apps/v4/lib/categories.ts), in its order.</summary>
    public static readonly IReadOnlyList<BlockCategory> Categories =
    [
        new("sidebar", "Sidebar"),
        new("dashboard", "Dashboard", Hidden: true),
        new("authentication", "Authentication", Hidden: true),
        new("login", "Login"),
        new("signup", "Signup"),
    ];

    /// <summary>The blocks /blocks shows, as shadcn's (apps/v4/app/(app)/blocks/page.tsx).</summary>
    public static readonly IReadOnlyList<string> Featured = ["dashboard-01", "sidebar-07", "sidebar-03", "login-03", "login-04"];

    /// <summary>The iframe's height when the registry gives none, as shadcn's.</summary>
    public const string DefaultHeight = "930px";

    // The components the CLI copies into componentsDir sit in Components/UI by default, so a block's files go beside
    // them: its parts in Components/, its page in Components/Pages/ (Blazix.Cli's Commands.Add).
    private const string PartsDirectory = "Components";
    private const string PagesDirectory = "Components/Pages";

    private const string RegistryNamespace = "Blazix.Registry.Nova.Components.";

    public static BlockCategory? FindCategory(string slug) =>
        Categories.FirstOrDefault(c => string.Equals(c.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public static RegistryBlock? Find(string name) => Sources.Item(name)?.Block;

    /// <summary>The blocks of a category, in the registry's order.</summary>
    public static IEnumerable<string> InCategory(string slug) =>
        Sources.Blocks().Where(b => b.Block.Categories.Contains(slug)).Select(b => b.Block.Name);

    /// <summary>The page component that /view/{name} renders: the nova copy's Blocks/Login01/Login.razor is Blazix.Registry.Nova.Components.Blocks.Login01.Login.</summary>
    public static Type? PageType(RegistryBlock block) =>
        typeof(Registry.Nova.ClassNames).Assembly.GetType(RegistryNamespace + Path.ChangeExtension(block.Page, null).Replace('/', '.'));

    /// <summary>The block's files as an app gets them: the page first, then its parts.</summary>
    public static IReadOnlyList<BlockFile> Files(string name)
    {
        if (Sources.Item(name) is not { Block: { } block } item)
        {
            return [];
        }
        return
        [
            .. item.Files.Select(file => new BlockFile(
                $"{(file == block.Page ? PagesDirectory : PartsDirectory)}/{Path.GetFileName(file)}",
                Sources.RegistryFile(file) ?? "")),
        ];
    }
}

/// <summary>A folder or file in a block's file tree: a file has a path and no children.</summary>
internal sealed record FileNode(string Name, string? Path, IReadOnlyList<FileNode>? Children)
{
    /// <summary>The tree of the given paths ("Components/Pages/Login.razor"), folders in the order their files come.</summary>
    public static IReadOnlyList<FileNode> Build(IEnumerable<string> paths)
    {
        var root = new Folder("");
        foreach (var path in paths)
        {
            var folder = root;
            var parts = path.Split('/');
            foreach (var name in parts[..^1])
            {
                var child = folder.Items.OfType<Folder>().FirstOrDefault(f => f.Name == name);
                if (child is null)
                {
                    child = new Folder(name);
                    folder.Items.Add(child);
                }
                folder = child;
            }
            folder.Items.Add(new FileNode(parts[^1], path, null));
        }
        return root.ToNode().Children!;
    }

    private sealed class Folder(string name)
    {
        public string Name { get; } = name;

        public List<object> Items { get; } = [];

        public FileNode ToNode() =>
            new(Name, null, [.. Items.Select(item => item is Folder folder ? folder.ToNode() : (FileNode)item)]);
    }
}
