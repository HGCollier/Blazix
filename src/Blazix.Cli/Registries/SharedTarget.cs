namespace Blazix.Cli.Registries;

/// <summary>Where an app keeps what other registries' items bring, and what its code becomes there.</summary>
/// <param name="Project">The project the components are in.</param>
/// <param name="Styles">The one Tailwind runs in, which is the host's for a .Client.</param>
/// <param name="Dir">blazix.json's componentsDir: Components/UI.</param>
/// <param name="Namespace">Its namespace.</param>
/// <param name="Parts">The folder componentsDir is in, for components made of others: Components.</param>
/// <param name="PartsNamespace">Its namespace.</param>
/// <param name="Pages">The app's pages folder.</param>
/// <param name="Rtl">Whether components are copied right-to-left ready.</param>
/// <param name="Paths">The folders add --path put items in, by the items' names.</param>
internal sealed record SharedTarget(Project Project, Project Styles, string Dir, string Namespace, string Parts, string PartsNamespace, string Pages, bool Rtl,
    IReadOnlyDictionary<string, string> Paths)
{
    /// <param name="Relative">Its path in the project.</param>
    /// <param name="IsPage">Whether it's a page.</param>
    public sealed record Placed(string Relative, string Content, bool IsPage);

    /// <summary>The item's files as add writes them. It throws for one that would be outside the project.</summary>
    public List<Placed> Files(SharedAddition addition)
    {
        var item = addition.Item;
        var files = item.Files.Select(file =>
        {
            var relative = Place(addition, file);
            SafePath.Resolve(Project.Directory, relative);
            return new Placed(relative, Render(item, file, relative), file.Type == "registry:page");
        }).ToList();
        return files.GroupBy(file => file.Relative, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1) is { } same
            ? throw new CliException($"{addition.Address} has two files for {same.Key}")
            : files;
    }

    private string Place(SharedAddition addition, SharedFile file)
    {
        var item = addition.Item;
        if (file.Target is { } target)
        {
            var slash = target.IndexOf('/');
            return target[..(slash + 1)] switch
            {
                "~/" => target[2..],
                "@ui/" => Under(Dir, target[4..]),
                "@components/" => Under(Parts, target[12..]),
                "@lib/" => Under(Under(Parts, "Lib"), target[5..]),
                "@pages/" => Under(Pages, target[7..]),
                _ => target,
            };
        }
        var name = SharedItem.FileName(file.Path);
        if (Paths.TryGetValue(addition.Key, out var path))
        {
            return Under(path, name);
        }
        return file.Type switch
        {
            // A folder for each component, as Blazix's own have.
            "registry:ui" => Under(Under(Dir, FolderName(item.Name)), name),
            "registry:lib" => Under(Under(Parts, "Lib"), name),
            "registry:page" => Under(Pages, name),
            _ => Under(Parts, name),
        };
    }

    private string Render(SharedItem item, SharedFile file, string relative)
    {
        // A registry:file is copied as it is, whatever it holds.
        if (file.Type is "registry:file" or "registry:item" || !SharedCode.IsCode(relative))
        {
            return file.Content!;
        }
        var folder = Path.GetDirectoryName(relative)!.Replace('\\', '/');
        var missing = file.Type switch
        {
            "registry:page" => null,
            "registry:ui" or "registry:lib" => folder == Dir ? null : Namespace,
            _ => folder == Parts ? null : PartsNamespace,
        };
        var code = SharedCode.Move(relative, file.Content!, item.Namespace, Namespace, missing);
        return Rtl ? Blazix.Cli.Rtl.Transform(relative, code) : code;
    }

    /// <summary>The app's namespaces the files are in, of the two its _Imports.razor gives every page.</summary>
    public IEnumerable<string> Usings(IEnumerable<Placed> files) =>
        files.Where(file => !file.IsPage && SharedCode.IsCode(file.Relative))
            .SelectMany(file => SharedCode.DeclaredNamespaces(file.Relative, file.Content).DefaultIfEmpty(SharedCode.IsRazor(file.Relative) ? FolderNamespace(file.Relative) : ""))
            .Where(ns => ns == Namespace || ns == PartsNamespace)
            .Distinct();

    private string FolderNamespace(string relative)
    {
        var folder = Path.GetDirectoryName(relative)!.Replace('\\', '/');
        if (folder == Dir)
        {
            return Namespace;
        }
        return folder == Parts ? PartsNamespace : "";
    }

    /// <summary>date-field is DateField.</summary>
    private static string FolderName(string item) =>
        string.Concat(item.Split('/', '-', '_', '.').Where(part => part.Length > 0).Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    private static string Under(string directory, string file) => directory.Length == 0 ? file : $"{directory}/{file}";
}
