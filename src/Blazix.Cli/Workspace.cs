using System.Text.Json.Nodes;

namespace Blazix.Cli;

/// <summary>
/// The projects a command works on. Usually one or two: an app, or a .Client and its host. With a shared library, the
/// components and the theme are in a Razor class library that several apps reference, as shadcn's monorepos keep them in
/// packages/ui, and each app keeps its pages and compiles its own CSS.
/// </summary>
/// <param name="Components">Where components go, whose blazix.json has the settings: the library, the .Client or the app.</param>
/// <param name="Styles">Where the theme is (Styles/theme.css): the library, or the project Tailwind runs in.</param>
/// <param name="App">Where a block's page and its parts go: the .Client or the app, or the library when it's used by itself.</param>
/// <param name="Host">The project Tailwind runs in, which serves the pages.</param>
internal sealed record Workspace(Project Components, Project Styles, Project App, Project Host)
{
    /// <summary>The app's componentsDir when a library has the components: only the folder it's in counts, for a block's parts.</summary>
    private const string AppComponentsDir = "Components/UI";

    /// <summary>Whether the app takes its components from a library.</summary>
    public bool IsShared => Components != App;

    /// <summary>Whether it's a library by itself, with no app to say what its Program.cs or pages are.</summary>
    public bool IsLibraryAlone => App.IsSharedLibrary;

    /// <summary>Every project, once.</summary>
    public IEnumerable<Project> Projects => new[] { Components, App, Host }.Distinct();

    /// <summary>The componentsDir a block's page and parts are placed beside.</summary>
    /// <param name="componentsDir">blazix.json's.</param>
    public string PartsBeside(string componentsDir) => IsShared ? AppComponentsDir : componentsDir;

    /// <summary>The project one of Blazix's items goes in.</summary>
    public Project ProjectOf(RegistryItem item) => item.IsBlock ? App : Components;

    /// <param name="app">The project with blazix.json, or the one init was pointed at.</param>
    public static Workspace Of(Project app)
    {
        var (components, host) = Layout(app);
        return LibraryOf(components) is { } library ? With(library, components, host) : new Workspace(components, host, components, host);
    }

    public static Workspace With(Project library, Project app, Project host)
    {
        // Two projects have a Components folder: what's written says which one it's in.
        library.OutputPrefix = library.Name + "/";
        return new Workspace(library, library, app, host);
    }

    /// <summary>The library an app's blazix.json names.</summary>
    private static Project? LibraryOf(Project app)
    {
        if ((string?)app.ReadConfig()?["library"] is not { } relative)
        {
            return null;
        }
        var path = Path.GetFullPath(Path.Combine(app.Directory, relative.Replace('\\', '/')));
        return File.Exists(path) || Directory.Exists(path)
            ? Project.Find(path)
            : throw new CliException($"{app.Name}'s blazix.json has its components in {relative}, which isn't there. Correct its \"library\".");
    }

    /// <summary>
    /// Where an app's own components go, and where Tailwind runs. A Blazor Web App with a .Client project keeps the
    /// components in the client, so pages on every render mode can use them, and Tailwind in the server host,
    /// which serves the CSS and can run the watcher. Either project can be the one init was pointed at.
    /// </summary>
    private static (Project Components, Project Host) Layout(Project target)
    {
        if (target.IsWebAssembly)
        {
            return (target, target.Host() ?? target);
        }
        return target.WebAssemblyClient() is { } client ? (client, target) : (target, target);
    }
}
