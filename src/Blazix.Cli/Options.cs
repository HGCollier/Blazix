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
        var options = new Options([], null, null, false, false, false, false);
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--project" or "-p": options = options with { Project = Next(args, ref i) }; break;
                case "--dir": options = options with { Dir = Next(args, ref i) }; break;
                case "--library": options = options with { Library = Next(args, ref i) }; break;
                case "--name" or "-n": options = options with { Name = Next(args, ref i) }; break;
                case "--template": options = options with { Template = Next(args, ref i) }; break;
                case "--overwrite": options = options with { Overwrite = true }; break;
                case "--skip-package": options = options with { SkipPackage = true }; break;
                case "--rtl": options = options with { Rtl = true }; break;
                case "--yes" or "-y": options = options with { Yes = true }; break;
                case "--all" or "-a": options = options with { All = true }; break;
                case "--json": options = options with { Json = true }; break;
                case "--keep-bootstrap": options = options with { KeepBootstrap = true }; break;
                case "--md": options = options with { Markdown = true }; break;
                case "--icon-library": options = options with { IconLibrary = Next(args, ref i) }; break;
                case "--from": options = options with { From = Next(args, ref i) }; break;
                case "--to": options = options with { To = Next(args, ref i) }; break;
                case "--style": options = options with { Style = Next(args, ref i) }; break;
                case "--base-color": options = options with { BaseColor = Next(args, ref i) }; break;
                case "--theme": options = options with { Theme = Next(args, ref i) }; break;
                case "--chart-color": options = options with { ChartColor = Next(args, ref i) }; break;
                case "--radius": options = options with { Radius = Next(args, ref i) }; break;
                case "--font": options = options with { Font = Next(args, ref i) }; break;
                case "--font-heading": options = options with { FontHeading = Next(args, ref i) }; break;
                case "--menu-accent": options = options with { MenuAccent = Next(args, ref i) }; break;
                case "--pointer": options = options with { Pointer = true }; break;
                case "--preset": options = options with { Preset = Next(args, ref i) }; break;
                case "--menu-color": options = options with { MenuColor = Next(args, ref i) }; break;
                case "--only": options = options with { Only = Next(args, ref i) }; break;
                case "--output" or "-o": options = options with { Output = Next(args, ref i) }; break;
                case "--query" or "-q": options = options with { Query = Next(args, ref i) }; break;
                case "--type": options = options with { Type = Next(args, ref i) }; break;
                // As shadcn's: init's --template and search's --type.
                case "-t":
                    var kind = Next(args, ref i);
                    options = options with { Type = kind, Template = kind };
                    break;
                case "--limit" or "-l": options = options with { Limit = Next(args, ref i) }; break;
                case "--offset": options = options with { Offset = Next(args, ref i) }; break;
                case "--dry-run": options = options with { DryRun = true }; break;
                case "--diff": options = options with { Diff = NextIfAny(args, ref i) }; break;
                case "--view": options = options with { View = NextIfAny(args, ref i) }; break;
                case "--path": options = options with { Path = Next(args, ref i) }; break;
                case "--client": options = options with { Client = Next(args, ref i) }; break;
                case var a when a.StartsWith('-'): throw new CliException($"unknown option '{a}'");
                default: options.Items.Add(args[i]); break;
            }
        }
        return options;
    }

    /// <summary>The value after an option that doesn't need one, or an empty string.</summary>
    private static string NextIfAny(string[] args, ref int i) => i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";

    private static string Next(string[] args, ref int i) =>
        ++i < args.Length ? args[i] : throw new CliException($"'{args[i - 1]}' needs a value");
}
