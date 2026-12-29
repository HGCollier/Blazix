namespace Blazix.Cli.Registries;

/// <summary>Where an app keeps what other registries' items bring, and what its code becomes there.</summary>
/// <param name="Workspace">The projects: with a library, ui and lib files go in it, and the rest in the app.</param>
/// <param name="Dir">blazix.json's componentsDir: Components/UI.</param>
/// <param name="Namespace">Its namespace.</param>
/// <param name="LibBeside">The folder the Lib folder is in, beside componentsDir: Components.</param>
/// <param name="Parts">The app's folder for components made of others: Components.</param>
/// <param name="PartsNamespace">Its namespace.</param>
/// <param name="Pages">The app's pages folder.</param>
/// <param name="Rtl">Whether components are copied right-to-left ready.</param>
/// <param name="Paths">The folders add --path put items in, by the project they're of and the items' names.</param>
internal sealed record SharedTarget(Workspace Workspace, string Dir, string Namespace, string LibBeside, string Parts, string PartsNamespace, string Pages, bool Rtl,
    IReadOnlyDictionary<(Project Project, string Item), string> Paths)
{
    /// <param name="Project">The project it goes in.</param>
    /// <param name="Relative">Its path in the project.</param>
    /// <param name="IsPage">Whether it's a page.</param>
    public sealed record Placed(Project Project, string Relative, string Content, bool IsPage)
    {
        /// <summary>Its path as the output shows it.</summary>
        public string Shown => Project.OutputPrefix + Relative;
    }

    /// <summary>The projects files are in, the library first. An item without files counts as the library's.</summary>
    public List<Project> Projects(IReadOnlyCollection<Placed> files) =>
        [.. new[] { Workspace.Components, Workspace.App }.Distinct().Where(project => files.Count == 0 ? project == Workspace.Components : files.Any(file => file.Project == project))];

    /// <summary>The item's files as add writes them. It throws for one that would be outside the project.</summary>
    public List<Placed> Files(SharedAddition addition)
    {
        var item = addition.Item;
        var files = item.Files.Select(file =>
        {
            var (project, relative) = Place(addition, file);
            SafePath.Resolve(project.Directory, relative);
            return new Placed(project, relative, Render(item, file, project, relative), file.Type == "registry:page");
        }).ToList();
        return files.GroupBy(file => file.Shown, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1) is { } same
            ? throw new CliException($"{addition.Address} has two files for {same.Key}")
            : files;
    }

    private (Project Project, string Relative) Place(SharedAddition addition, SharedFile file)
    {
        var item = addition.Item;
        var (library, app) = (Workspace.Components, Workspace.App);
        if (file.Target is { } target)
        {
            var slash = target.IndexOf('/');
            return target[..(slash + 1)] switch
            {
                "~/" => (app, target[2..]),
                "@ui/" => (library, Under(Dir, target[4..])),
                "@components/" => (app, Under(Parts, target[12..])),
                "@lib/" => (library, Under(Under(LibBeside, "Lib"), target[5..])),
                "@pages/" => (app, Under(Pages, target[7..])),
                _ => (app, target),
            };
        }
        var name = SharedItem.FileName(file.Path);
        var place = file.Type switch
        {
            // A folder for each component, as Blazix's own have.
            "registry:ui" => (library, Under(Under(Dir, FolderName(item.Name)), name)),
            "registry:lib" => (library, Under(Under(LibBeside, "Lib"), name)),
            "registry:page" => (app, Under(Pages, name)),
            _ => (app, Under(Parts, name)),
        };
        return Paths.TryGetValue((place.Item1, addition.Key), out var path) ? (place.Item1, Under(path, name)) : place;
    }

    private string Render(SharedItem item, SharedFile file, Project project, string relative)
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
            "registry:ui" or "registry:lib" => project == Workspace.Components && folder == Dir ? null : Namespace,
            _ => project == Workspace.App && folder == Parts ? null : PartsNamespace,
        };
        var code = SharedCode.Move(relative, file.Content!, item.Namespace, Namespace, missing);
        return Rtl ? Blazix.Cli.Rtl.Transform(relative, code) : code;
    }

    /// <summary>The app's namespaces the files are in, of the two its _Imports.razor gives every page.</summary>
    public IEnumerable<string> Usings(IEnumerable<Placed> files) =>
        files.Where(file => !file.IsPage && SharedCode.IsCode(file.Relative))
            .SelectMany(file => SharedCode.DeclaredNamespaces(file.Relative, file.Content).DefaultIfEmpty(SharedCode.IsRazor(file.Relative) ? FolderNamespace(file) : ""))
            .Where(ns => ns == Namespace || ns == PartsNamespace)
            .Distinct();

    private string FolderNamespace(Placed file)
    {
        var folder = Path.GetDirectoryName(file.Relative)!.Replace('\\', '/');
        if (file.Project == Workspace.Components && folder == Dir)
        {
            return Namespace;
        }
        return file.Project == Workspace.App && folder == Parts ? PartsNamespace : "";
    }

    /// <summary>date-field is DateField.</summary>
    private static string FolderName(string item) =>
        string.Concat(item.Split('/', '-', '_', '.').Where(part => part.Length > 0).Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    private static string Under(string directory, string file) => directory.Length == 0 ? file : $"{directory}/{file}";
}
