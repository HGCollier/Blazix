using System.Text.RegularExpressions;

namespace Blazix.Cli;

/// <summary>shadcn's init --name: creates a Blazor app from dotnet new's templates, and sets it up.</summary>
internal static partial class Commands
{
    /// <summary>What --template takes, and the dotnet new template and options for each. Every page is interactive, as in a React app.</summary>
    private static readonly Dictionary<string, string[]> AppTemplates = new()
    {
        ["server"] = ["blazor", "--interactivity", "Server", "--all-interactive"],
        ["webassembly"] = ["blazor", "--interactivity", "WebAssembly", "--all-interactive"],
        ["auto"] = ["blazor", "--interactivity", "Auto", "--all-interactive"],
        ["standalone"] = ["blazorwasm"],
    };

    private const string HomePage = """
        @page "/"

        <PageTitle>Home</PageTitle>

        <div class="flex min-h-svh p-6">
            <div class="flex max-w-md min-w-0 flex-col gap-4 text-sm leading-loose">
                <div>
                    <h1 class="font-medium outline-none">Project ready!</h1>
                    <p>You may now add components and start building.</p>
                    <p>We&apos;ve already added the button component for you.</p>
                    <Button Class="mt-2">Button</Button>
                </div>
            </div>
        </div>

        """;

    /// <summary>Creates the app in a folder of its name, sets it up as init does an existing one, and adds the button its page shows.</summary>
    private static int InitNew(Options options, string version)
    {
        var name = options.Name!;
        var template = options.Template ?? "server";
        if (options.Project is not null)
        {
            throw new CliException("--name creates an app and --project sets up one you have: pass one");
        }
        if (!AppTemplates.TryGetValue(template, out var arguments))
        {
            throw new CliException($"unknown template '{template}'. Available: {string.Join(", ", AppTemplates.Keys)}");
        }
        if (!AppName.IsMatch(name))
        {
            throw new CliException($"'{name}' can't be a project's name: use letters, digits, '.', '-' and '_', and start with a letter");
        }
        var folder = Path.GetFullPath(name);
        if (Directory.Exists(folder) || File.Exists(folder))
        {
            throw new CliException($"there's already a {name} here. For another name, change --name; to set up an app you have, run init --project {name}.");
        }

        Console.WriteLine($"Creating {name} (dotnet new {string.Join(' ', arguments)})");
        // --empty: without the sample pages, and the Bootstrap they're styled with.
        var (created, output) = Project.RunDotnet(["new", .. arguments, "--empty", "--no-restore", "--name", name, "--output", folder]);
        if (!created)
        {
            throw new CliException($"dotnet new couldn't create {name}. It needs the .NET SDK, version 10 or later.\n{output}".TrimEnd());
        }

        // The two-project templates put them in a folder each.
        var host = Path.Combine(folder, name, name + ".csproj");
        var projectFile = File.Exists(host) ? host : Path.Combine(folder, name + ".csproj");
        var inProject = options with { Name = null, Template = null, Project = projectFile };
        try
        {
            SetUp(inProject, version, isNew: true);
        }
        catch (CliException)
        {
            // An option it didn't take, or a font it couldn't download: the same command works once that's put right.
            Directory.Delete(folder, recursive: true);
            throw;
        }

        var workspace = Workspace.Of(Project.Find(projectFile));
        foreach (var project in workspace.Projects)
        {
            project.AddToSolutionIn(Directory.GetCurrentDirectory());
        }
        // For the page, not to replace a library's button.
        Add(inProject with { Items = ["button"], Overwrite = false }, version);
        workspace.App.WriteFile($"{PagesDirectory(workspace.App, "Components/UI")}/Home.razor", HomePage);

        var watch = projectFile == host ? $"dotnet watch --project {name}" : "dotnet watch";
        Console.WriteLine($"""

            Created {name}. Next:
              cd {name}
              dnx {Dnx.Tool} add dropdown-menu
              {watch}
            """);
        return 0;
    }

    [GeneratedRegex(@"^\p{L}[\p{L}\p{Nd}_-]*(\.[\p{L}\p{Nd}_-]+)*\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AppName { get; }
}
