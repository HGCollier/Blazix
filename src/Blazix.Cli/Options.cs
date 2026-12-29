namespace Blazix.Cli;

internal sealed record Options(List<string> Items, string? Project, string? Dir, bool Overwrite, bool SkipPackage, bool Rtl, bool Yes, string? IconLibrary = null, string? From = null, string? To = null, bool All = false, bool Json = false, bool KeepBootstrap = false, bool Markdown = false,
    string? BaseColor = null, string? Theme = null, string? ChartColor = null, string? Radius = null, string? Font = null, string? FontHeading = null,
    string? MenuAccent = null, bool Pointer = false, string? Style = null, string? Preset = null, string? MenuColor = null, string? Only = null, string? Output = null,
    string? Query = null, string? Type = null, string? Limit = null, string? Offset = null,
    bool DryRun = false, string? Diff = null, string? View = null, string? Path = null, string? Client = null, string? Library = null, string? Name = null, string? Template = null)
{
    /// <summary>Whether add only shows what it would do. --diff and --view are empty when they were given no path.</summary>
    public bool IsPreview => DryRun || Diff is not null || View is not null;

    public static Options Parse(string[] args)
    {
        var items = new List<string>();
        string? project = null, dir = null;
        string? iconLibrary = null, from = null, to = null;
        string? style = null, baseColor = null, theme = null, chartColor = null, radius = null, font = null, fontHeading = null, menuAccent = null;
        string? preset = null, menuColor = null, only = null, output = null, diff = null, view = null, path = null;
        string? query = null, type = null, limit = null, offset = null, client = null, library = null, name = null, template = null;
        bool overwrite = false, skipPackage = false, rtl = false, yes = false, all = false, json = false, keepBootstrap = false, markdown = false, pointer = false, dryRun = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--project" or "-p": project = Next(args, ref i); break;
                case "--dir": dir = Next(args, ref i); break;
                case "--library": library = Next(args, ref i); break;
                case "--name" or "-n": name = Next(args, ref i); break;
                case "--template": template = Next(args, ref i); break;
                case "--overwrite": overwrite = true; break;
                case "--skip-package": skipPackage = true; break;
                case "--rtl": rtl = true; break;
                case "--yes" or "-y": yes = true; break;
                case "--all" or "-a": all = true; break;
                case "--json": json = true; break;
                case "--keep-bootstrap": keepBootstrap = true; break;
                case "--md": markdown = true; break;
                case "--icon-library": iconLibrary = Next(args, ref i); break;
                case "--from": from = Next(args, ref i); break;
                case "--to": to = Next(args, ref i); break;
                case "--style": style = Next(args, ref i); break;
                case "--base-color": baseColor = Next(args, ref i); break;
                case "--theme": theme = Next(args, ref i); break;
                case "--chart-color": chartColor = Next(args, ref i); break;
                case "--radius": radius = Next(args, ref i); break;
                case "--font": font = Next(args, ref i); break;
                case "--font-heading": fontHeading = Next(args, ref i); break;
                case "--menu-accent": menuAccent = Next(args, ref i); break;
                case "--pointer": pointer = true; break;
                case "--preset": preset = Next(args, ref i); break;
                case "--menu-color": menuColor = Next(args, ref i); break;
                case "--only": only = Next(args, ref i); break;
                case "--output" or "-o": output = Next(args, ref i); break;
                case "--query" or "-q": query = Next(args, ref i); break;
                case "--type": type = Next(args, ref i); break;
                // As shadcn's: init's --template and search's --type.
                case "-t": type = template = Next(args, ref i); break;
                case "--limit" or "-l": limit = Next(args, ref i); break;
                case "--offset": offset = Next(args, ref i); break;
                case "--dry-run": dryRun = true; break;
                case "--diff": diff = NextIfAny(args, ref i); break;
                case "--view": view = NextIfAny(args, ref i); break;
                case "--path": path = Next(args, ref i); break;
                case "--client": client = Next(args, ref i); break;
                case var a when a.StartsWith('-'): throw new CliException($"unknown option '{a}'");
                default: items.Add(args[i]); break;
            }
        }
        return new Options(items, project, dir, overwrite, skipPackage, rtl, yes, iconLibrary, from, to, all, json, keepBootstrap, markdown,
            baseColor, theme, chartColor, radius, font, fontHeading, menuAccent, pointer, style, preset, menuColor, only, output,
            query, type, limit, offset, dryRun, diff, view, path, client, library, name, template);
    }

    /// <summary>The value after an option that doesn't need one, or an empty string.</summary>
    private static string NextIfAny(string[] args, ref int i) => i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";

    private static string Next(string[] args, ref int i) =>
        ++i < args.Length ? args[i] : throw new CliException($"'{args[i - 1]}' needs a value");
}
