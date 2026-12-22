namespace Blazix.Cli.Registries;

/// <summary>Where someone else's registry may write: files inside the project, and not Git's or the build's own folders.</summary>
internal static class SafePath
{
    private static readonly string[] OffLimits = [".git", "bin", "obj"];

    // Names Windows opens as devices, whatever the extension.
    private static readonly string[] Devices = ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(1, 9).SelectMany(n => new[] { $"COM{n}", $"LPT{n}" })];

    /// <summary>Why a relative path from a registry can't be used, or null when it can. The same on every system, so a registry works everywhere or nowhere.</summary>
    public static string? Problem(string path)
    {
        if (path.Length == 0 || path.EndsWith('/'))
        {
            return "names no file";
        }
        if (path.Contains('\\'))
        {
            return "has a backslash; use /";
        }
        if (path.StartsWith('/') || path.Contains(':'))
        {
            return "isn't relative";
        }
        if (path.Any(c => char.IsControl(c) || "<>\"|?*".Contains(c)))
        {
            return "has a character file names can't have";
        }
        var segments = path.Split('/');
        // Windows drops trailing dots and spaces, so a name of dots and spaces can mean the folder above.
        if (Array.Exists(segments, s => s.Length == 0 || s.EndsWith('.') || s.EndsWith(' ')))
        {
            return "has an empty folder, or one that ends with a dot or a space";
        }
        if (Array.Exists(segments, s => Devices.Contains(s.Split('.')[0].TrimEnd(), StringComparer.OrdinalIgnoreCase)))
        {
            return "has a name Windows reserves";
        }
        return Array.Find(segments, s => OffLimits.Contains(s, StringComparer.OrdinalIgnoreCase)) is { } folder ? $"is in {folder}, which registries can't write to" : null;
    }

    /// <summary>
    /// The full path of a file in <paramref name="root"/>, checked again once it's resolved: a link in the project can lead out
    /// of it, and an item must not write there.
    /// </summary>
    public static string Resolve(string root, string relative)
    {
        if (Problem(relative) is { } problem)
        {
            throw new CliException($"'{Terminal.Clean(relative)}' {problem}");
        }
        var realRoot = Real(Path.GetFullPath(root));
        var full = Path.GetFullPath(Path.Combine(root, relative));
        var real = Real(full);
        return real.StartsWith(Path.TrimEndingDirectorySeparator(realRoot) + Path.DirectorySeparatorChar, Comparison)
            ? full
            : throw new CliException($"'{Terminal.Clean(relative)}' leads out of the project ({real}), so blazix won't write it");
    }

    private static StringComparison Comparison => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>The path with the links among its existing folders, and the file itself, followed.</summary>
    private static string Real(string path)
    {
        while (Path.GetDirectoryName(path) is { } parent)
        {
            var here = Path.Combine(Real(parent), Path.GetFileName(path));
            FileSystemInfo info = Directory.Exists(here) ? new DirectoryInfo(here) : new FileInfo(here);
            // LinkTarget is set for a link to nothing too, which writing would create.
            if (info.LinkTarget is null)
            {
                return here;
            }
            path = Path.GetFullPath(info.ResolveLinkTarget(returnFinalTarget: true)!.FullName);
        }
        return path;
    }
}
