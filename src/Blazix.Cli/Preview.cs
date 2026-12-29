using Blazix.Cli.Registries;

namespace Blazix.Cli;

/// <summary>
/// What add would write, for --dry-run, --diff and --view. The project it's set on (<see cref="Project.Preview"/>) records its
/// writes here rather than on disk, and reads them back, so add runs as it always does.
/// </summary>
/// <param name="root">The folder the files are named from: the components' project.</param>
internal sealed class Preview(string root)
{
    private readonly Dictionary<string, Entry> _files = [];
    private readonly Dictionary<string, List<bool>> _assets = [];
    private readonly Dictionary<string, string> _packages = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="Before">The file on disk; null when there is none.</param>
    /// <param name="After">The file add has for it.</param>
    /// <param name="Kept">Whether add would leave the one on disk: it's there, and --overwrite wasn't given.</param>
    /// <param name="Merged">Whether add changes a part of the file (a stylesheet, _Imports.razor) rather than replacing it.</param>
    private sealed record Entry(string Name, string? Before, string After, bool Kept, bool Merged)
    {
        public bool IsSame => Before is not null && LineDiff.Compare(Before, After, "", "").IsEmpty;

        public string Action
        {
            get
            {
                if (Before is null)
                {
                    return "create";
                }
                if (IsSame)
                {
                    return "unchanged";
                }
                if (Kept)
                {
                    return "keep";
                }
                return Merged ? "update" : "overwrite";
            }
        }
    }

    public void Write(string full, string content, bool overwrite, bool merged)
    {
        var before = _files.TryGetValue(full, out var earlier) ? earlier.Before : ReadDisk(full);
        _files[full] = new Entry(Path.GetRelativePath(root, full).Replace('\\', '/'), before, content, before is not null && !overwrite, merged);
    }

    /// <summary>The file as add would leave it, or null when it doesn't write it.</summary>
    public string? Read(string full)
    {
        if (!_files.TryGetValue(full, out var entry))
        {
            return null;
        }
        return entry.Kept ? entry.Before : entry.After;
    }

    /// <summary>A file that isn't text (a font's), which is listed with the rest of its folder.</summary>
    public void AddAsset(string full)
    {
        var folder = Path.GetRelativePath(root, Path.GetDirectoryName(full)!).Replace('\\', '/');
        if (!_assets.TryGetValue(folder, out var files))
        {
            _assets[folder] = files = [];
        }
        files.Add(File.Exists(full));
    }

    public void AddPackage(string id, string? version) => _packages.TryAdd(id, version ?? "(latest)");

    private static string? ReadDisk(string full) => File.Exists(full) ? File.ReadAllText(full) : null;

    /// <summary>shadcn's add --dry-run: each file, and what would happen to it, and the packages.</summary>
    public void PrintSummary()
    {
        Console.WriteLine($"\nFiles ({_files.Count + _assets.Values.Sum(files => files.Count)})");
        foreach (var file in _files.Values)
        {
            Console.WriteLine($"  {file.Action,-10} {Clean(file.Name)}");
        }
        foreach (var (folder, files) in _assets)
        {
            Console.WriteLine($"  {(files.Contains(false) ? "create" : "unchanged"),-10} {Clean(folder)}/ ({files.Count} files)");
        }
        if (_packages.Count > 0)
        {
            Console.WriteLine($"\nPackages ({_packages.Count})");
            foreach (var (id, version) in _packages)
            {
                Console.WriteLine($"  {id} {version}");
            }
        }
        if (_files.Values.Any(file => file.Action == "keep"))
        {
            Console.WriteLine("\nkeep: yours is different, and stays. --overwrite replaces it.");
        }
    }

    /// <summary>The last lines of --dry-run, after the steps add leaves to people.</summary>
    public static void PrintNextSteps() => Console.WriteLine("""

        Nothing was written. To see the changes, use --diff, and to see the files, --view. Both take part of a file's path.
        To write them, run it without --dry-run.
        """);

    /// <summary>shadcn's add --diff: the changes to each file, or to those whose path has <paramref name="path"/> in it.</summary>
    public void PrintDiff(string path)
    {
        var changed = Matching(path).Where(file => !file.IsSame).ToList();
        foreach (var file in changed)
        {
            var after = file.Kept ? "with --overwrite" : "after add";
            foreach (var line in LineDiff.Compare(file.Before ?? "", file.After, $"{file.Name} ({(file.Before is null ? "new" : "yours")})", $"{file.Name} ({after})").Unified)
            {
                Console.WriteLine(Clean(line));
            }
        }
        Console.WriteLine(changed.Count == 0 ? "No changes." : "\nNothing was written.");
    }

    /// <summary>shadcn's add --view: each file as add has it, or those whose path has <paramref name="path"/> in it.</summary>
    public void PrintFiles(string path)
    {
        foreach (var file in Matching(path))
        {
            Console.WriteLine($"--- {Clean(file.Name)} ({file.Action})");
            Console.WriteLine(Clean(file.After.ReplaceLineEndings("\n").TrimEnd('\n')));
            Console.WriteLine();
        }
        Console.WriteLine("Nothing was written.");
    }

    private List<Entry> Matching(string path)
    {
        var part = path.Replace('\\', '/');
        var files = _files.Values.Where(file => file.Name.Contains(part, StringComparison.OrdinalIgnoreCase)).ToList();
        return files.Count > 0 ? files : throw new CliException($"add wouldn't write a file with '{path}' in its path. --dry-run lists them");
    }

    // Other registries' files, on their way to the terminal. Tabs are the one control character code has.
    private static string Clean(string text) => string.Join('\t', text.Split('\t').Select(Terminal.Clean));
}
