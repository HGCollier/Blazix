using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Blazix.Cli.Registries;

namespace Blazix.Cli;

internal sealed partial class Project
{
    private static readonly string[] ImportsCandidates = ["Components/_Imports.razor", "_Imports.razor"];

    // The folders beside a project are anyone's: one that can't be read has nothing to find.
    private static readonly EnumerationOptions Readable = new() { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.None };

    private Project(string path)
    {
        FilePath = path;
        Directory = Path.GetDirectoryName(path)!;
        Name = Path.GetFileNameWithoutExtension(path);
        var match = RootNamespaceElement.Match(File.ReadAllText(path));
        RootNamespace = match.Success ? match.Groups[1].Value : string.Join('.', Name.Split('.').Select(Identifier));
    }

    public string Directory { get; }
    public string Name { get; }
    public string RootNamespace { get; }
    public string FilePath { get; }

    /// <summary>Where writes go instead of the disk, when add only shows them. Shared with the host or client found from this project.</summary>
    public Preview? Preview { get; set; }

    /// <summary>What a file's path starts with where the output names one: a shared library's name, or nothing.</summary>
    public string OutputPrefix { get; set; } = "";

    /// <summary>
    /// A Razor class library whose components and theme the apps that reference it share. One with a Tailwind.targets of its
    /// own compiles its own CSS, as init set libraries up before 0.17.0, and is treated as an app.
    /// </summary>
    public bool IsSharedLibrary => IsRazorLibrary && !Exists("Tailwind.targets");

    public bool IsRazorLibrary => RazorSdk.IsMatch(File.ReadAllText(FilePath));

    /// <summary>
    /// Where the browser finds the project's wwwroot, from the app's: a library's static files are under its package's name.
    /// </summary>
    public string AssetPath => IsSharedLibrary ? $"_content/{PackageId}/" : "";

    private string PackageId
    {
        get
        {
            var xml = File.ReadAllText(FilePath);
            var match = new[] { PackageIdElement.Match(xml), AssemblyNameElement.Match(xml) }.FirstOrDefault(m => m.Success);
            return match?.Groups[1].Value ?? Name;
        }
    }

    /// <summary>The project's blazix.json, or null when it has none.</summary>
    public JsonObject? ReadConfig()
    {
        if (!Exists("blazix.json") || ReadText("blazix.json") is not { } text || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        try
        {
            return SharedItem.Parse(text) as JsonObject;
        }
        catch (JsonException ex)
        {
            throw new CliException($"{FullPath("blazix.json")} isn't valid JSON, which has no comments or trailing commas: {ex.Message}");
        }
    }

    /// <summary>A Blazor WebAssembly project: a standalone app, or the .Client of a Blazor Web App (Auto/WebAssembly).</summary>
    public bool IsWebAssembly => WebAssemblySdk.IsMatch(File.ReadAllText(FilePath));

    /// <summary>The Blazor WebAssembly project this host references, if exactly one (a Blazor Web App's .Client).</summary>
    public Project? WebAssemblyClient()
    {
        var clients = ProjectReferences().Where(File.Exists).Select(p => new Project(p) { Preview = Preview }).Where(p => p.IsWebAssembly).ToList();
        return clients is [var single] ? single : null;
    }

    /// <summary>The project that references this one, looked for beside it (a .Client's server host).</summary>
    public Project? Host()
    {
        var parent = Path.GetDirectoryName(Directory);
        if (parent is null)
        {
            return null;
        }
        var candidates = System.IO.Directory.GetFiles(parent, "*.csproj", Readable)
            .Concat(System.IO.Directory.GetDirectories(parent, "*", Readable).SelectMany(d => System.IO.Directory.GetFiles(d, "*.csproj", Readable)))
            .Where(p => !SamePath(p, FilePath))
            .Select(p => new Project(Path.GetFullPath(p)) { Preview = Preview })
            .Where(p => p.ProjectReferences().Any(r => SamePath(r, FilePath)))
            .ToList();
        return candidates is [var single] ? single : null;
    }

    /// <summary>A path from this project's folder, with forward slashes (for CSS and MSBuild globs).</summary>
    public string RelativePathTo(string path) => Path.GetRelativePath(Directory, path).Replace('\\', '/');

    private IEnumerable<string> ProjectReferences() =>
        ProjectReferenceElement.Matches(File.ReadAllText(FilePath))
            .Select(m => Path.GetFullPath(Path.Combine(Directory, m.Groups[1].Value.Replace('\\', Path.DirectorySeparatorChar))));

    private static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b),
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>
    /// Adds an MSBuild property to the project, unless one of that name is already set.
    /// </summary>
    public void AddProperty(string name, string value, string comment)
    {
        var xml = File.ReadAllText(FilePath);
        if (xml.Contains($"<{name}>", StringComparison.Ordinal))
        {
            return;
        }
        // Before the Tailwind.targets import, which reads it.
        var index = xml.IndexOf("<Import Project=\"Tailwind.targets\"", StringComparison.Ordinal);
        index = index >= 0 ? xml.LastIndexOf('\n', index) + 1 : xml.LastIndexOf("</Project>", StringComparison.Ordinal);
        xml = xml[..index] + $"  <PropertyGroup>\n    <!-- {comment} -->\n    <{name}>{value}</{name}>\n  </PropertyGroup>\n\n" + xml[index..];
        File.WriteAllText(FilePath, xml);
        Console.WriteLine($"  set {name} in {Path.GetFileName(FilePath)}");
    }

    /// <param name="path">The project, or a folder; the current one when null.</param>
    /// <param name="quiet">Whether to leave out which project it picked in a solution's folder.</param>
    public static Project Find(string? path, bool quiet = false)
    {
        path ??= System.IO.Directory.GetCurrentDirectory();
        if (System.IO.Directory.Exists(path))
        {
            path = ProjectFileIn(path, quiet);
        }
        return File.Exists(path) ? new Project(Path.GetFullPath(path)) : throw new CliException($"'{path}' not found");
    }

    private static string ProjectFileIn(string directory, bool quiet) => System.IO.Directory.GetFiles(directory, "*.csproj") switch
    {
        [var single] => single,
        [] => ProjectInSolutionFolder(directory, quiet)
              ?? throw new CliException("no .csproj in this folder. Run inside your Blazor project, pass --project, or create an app with init --name MyApp."),
        _ => throw new CliException("several .csproj files here. Pass --project <path>."),
    };

    /// <summary>
    /// A solution folder with a project per subfolder, as <c>dotnet new blazor --interactivity Auto</c> makes it: the
    /// only project, or the one Blazor Web App host whose .Client is beside it (test projects don't count).
    /// </summary>
    private static string? ProjectInSolutionFolder(string directory, bool quiet)
    {
        var projects = System.IO.Directory.GetDirectories(directory)
            .SelectMany(d => System.IO.Directory.GetFiles(d, "*.csproj", Readable))
            .Select(p => new Project(Path.GetFullPath(p)))
            .ToList();
        if (projects is [var only])
        {
            return only.FilePath;
        }
        // Apps beside the library they share: one app is the one meant.
        var sharing = projects.Where(p => p.ReadConfig()?["library"] is not null).ToList();
        if (sharing is [var app])
        {
            if (!quiet)
            {
                Console.WriteLine($"Using {app.Name}, the app in this folder");
            }
            return app.FilePath;
        }
        var hosts = projects
            .Where(p => p.WebAssemblyClient() is { } client && projects.Any(other => SamePath(other.FilePath, client.FilePath)))
            .ToList();
        if (hosts is not [var host])
        {
            return projects.Count > 1
                ? throw new CliException($"several projects in this folder's subfolders ({string.Join(", ", projects.Select(p => p.Name))}). Pass --project <path>.")
                : null;
        }
        if (!quiet)
        {
            Console.WriteLine($"Using {host.Name}, the Blazor Web App in this folder");
        }
        return host.FilePath;
    }

    /// <summary>The project's Program.cs, if it has one.</summary>
    public string? ProgramFile => File.Exists(Full("Program.cs")) ? Full("Program.cs") : null;

    /// <summary>Whether the project's Program.cs mentions this text (a service it registers).</summary>
    public bool ProgramMentions(string text) =>
        ProgramFile is { } program && File.ReadAllText(program).Contains(text, StringComparison.Ordinal);

    // Mirrors how Razor turns folder names into namespace segments.
    public static string Identifier(string segment)
    {
        var cleaned = NonIdentifierChar.Replace(segment, "_");
        return char.IsDigit(cleaned[0]) ? "_" + cleaned : cleaned;
    }

    public bool Exists(string relative) => Preview?.Read(Full(relative)) is not null || File.Exists(Full(relative));

    public string ReadText(string relative) => Preview?.Read(Full(relative)) ?? File.ReadAllText(Full(relative));

    /// <summary>Writes a file that has the project's own content too: a stylesheet or settings with something added.</summary>
    public void UpdateFile(string relative, string content)
    {
        if (Preview is null)
        {
            WriteFile(relative, content);
            return;
        }
        Preview.Write(Full(relative), content, overwrite: true, merged: true);
    }

    public void WriteFile(string relative, string content, bool overwrite = true)
    {
        var full = Full(relative);
        if (Preview is not null)
        {
            Preview.Write(full, content, overwrite, merged: false);
            return;
        }
        if (File.Exists(full) && !overwrite)
        {
            Console.WriteLine($"  kept {OutputPrefix}{relative} (already exists{(relative.EndsWith(".css") ? "" : $"; --overwrite to replace, or dnx {Dnx.Tool} diff to compare")})");
            return;
        }
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        Console.WriteLine($"  wrote {OutputPrefix}{relative}");
    }

    /// <summary>Writes a binary file (a font), replacing one there, without a line of output for each.</summary>
    public void WriteBytes(string relative, byte[] content)
    {
        var full = Full(relative);
        if (Preview is not null)
        {
            Preview.AddAsset(full);
            return;
        }
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, content);
    }

    public bool MoveIfExists(string from, string to)
    {
        if (!File.Exists(Full(from)) || File.Exists(Full(to)))
        {
            return false;
        }
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(Full(to))!);
        File.Move(Full(from), Full(to));
        Console.WriteLine($"  moved {from} -> {to} (now imported by Styles/app.css)");
        return true;
    }

    /// <summary>
    /// Adds files outside the project to TailwindSources, the property that has a change to them rebuild the CSS: globs
    /// from the project's folder.
    /// </summary>
    public void AddTailwindSources(IReadOnlyList<string> globs, string comment)
    {
        var xml = File.ReadAllText(FilePath);
        if (TailwindSourcesElement.Match(xml) is not { Success: true } match)
        {
            AddProperty("TailwindSources", string.Join(';', globs), comment);
            return;
        }
        var current = match.Groups[1].Value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var missing = globs.Except(current).ToList();
        if (missing.Count == 0)
        {
            return;
        }
        var group = match.Groups[1];
        File.WriteAllText(FilePath, xml[..group.Index] + string.Join(';', current.Concat(missing)) + xml[(group.Index + group.Length)..]);
        Console.WriteLine($"  added {string.Join(" and ", missing)} to TailwindSources in {Path.GetFileName(FilePath)}");
    }

    /// <summary>Leaves a file of the project's out of what an app that references it publishes.</summary>
    public void KeepFromPublishing(string file)
    {
        var xml = File.ReadAllText(FilePath);
        if (xml.Contains($"<Content Update=\"{file}\"", StringComparison.Ordinal))
        {
            return;
        }
        var index = xml.LastIndexOf("</Project>", StringComparison.Ordinal);
        File.WriteAllText(FilePath, xml[..index] + $"  <ItemGroup>\n    <Content Update=\"{file}\" CopyToPublishDirectory=\"Never\" />\n  </ItemGroup>\n\n" + xml[index..]);
    }

    /// <summary>References another project, unless this one does already.</summary>
    public void AddProjectReference(Project other)
    {
        if (ProjectReferences().Any(path => SamePath(path, other.FilePath)))
        {
            return;
        }
        var xml = File.ReadAllText(FilePath);
        var index = xml.LastIndexOf("</Project>", StringComparison.Ordinal);
        xml = xml[..index] + $"  <ItemGroup>\n    <ProjectReference Include=\"{RelativePathTo(other.FilePath)}\" />\n  </ItemGroup>\n\n" + xml[index..];
        File.WriteAllText(FilePath, xml);
        Console.WriteLine($"  referenced {other.Name} from {Path.GetFileName(FilePath)}");
    }

    /// <summary>
    /// Creates an empty Razor class library. It names no package: Blazix.Primitives, which init adds, brings Blazor's.
    /// </summary>
    /// <param name="path">Its .csproj.</param>
    /// <param name="app">The app it's for, whose target framework it takes.</param>
    public static Project CreateLibrary(string path, Project app)
    {
        var framework = TargetFrameworkElement.Match(File.ReadAllText(app.FilePath)) is { Success: true } match ? match.Groups[1].Value : "net10.0";
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, $"""
            <Project Sdk="Microsoft.NET.Sdk.Razor">

              <PropertyGroup>
                <TargetFramework>{framework}</TargetFramework>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>

              <ItemGroup>
                <SupportedPlatform Include="browser" />
              </ItemGroup>

            </Project>

            """.ReplaceLineEndings("\n"));
        var library = new Project(path);
        File.WriteAllText(library.Full("_Imports.razor"), """
            @using Microsoft.AspNetCore.Components.Forms
            @using Microsoft.AspNetCore.Components.Routing
            @using Microsoft.AspNetCore.Components.Web
            @using Microsoft.JSInterop

            """.ReplaceLineEndings("\n"));
        Console.WriteLine($"  created {library.Name}, a Razor class library, in {app.RelativePathTo(library.Directory)}");
        return library;
    }

    /// <summary>Adds the other project to the solution this one is in, if there's one, looked for in the folders above it.</summary>
    public void AddToSolution(Project other)
    {
        for (var folder = Directory; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            var solutions = System.IO.Directory.GetFiles(folder, "*.sln").Concat(System.IO.Directory.GetFiles(folder, "*.slnx")).ToList();
            if (solutions.Count == 0)
            {
                continue;
            }
            // Only a solution of this project's: the nearest one could be someone else's.
            var mine = solutions.Where(file => File.ReadAllText(file).Contains(Path.GetFileName(FilePath), StringComparison.OrdinalIgnoreCase)).ToList();
            if (mine is [var solution])
            {
                other.AddTo(solution);
            }
            return;
        }
    }

    /// <summary>Adds this project to the solution in a folder, if it has exactly one.</summary>
    public void AddToSolutionIn(string folder)
    {
        if (System.IO.Directory.GetFiles(folder, "*.sln").Concat(System.IO.Directory.GetFiles(folder, "*.slnx")).ToList() is [var solution])
        {
            AddTo(solution);
        }
    }

    private void AddTo(string solution)
    {
        if (File.ReadAllText(solution).Contains(Path.GetFileName(FilePath), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        var (added, output) = RunDotnet("sln", solution, "add", FilePath);
        Console.WriteLine(added
            ? $"  added {Name} to {Path.GetFileName(solution)}"
            : $"  ! couldn't add {Name} to {Path.GetFileName(solution)}; add it yourself\n{output}");
    }

    public void AddImport(string targetsFile)
    {
        var xml = File.ReadAllText(FilePath);
        if (xml.Contains($"\"{targetsFile}\"", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        var index = xml.LastIndexOf("</Project>", StringComparison.Ordinal);
        xml = xml[..index] + $"  <Import Project=\"{targetsFile}\" />\n\n" + xml[index..];
        File.WriteAllText(FilePath, xml);
        Console.WriteLine($"  imported {targetsFile} in {Path.GetFileName(FilePath)}");
    }

    /// <summary>
    /// A C# global using (&lt;Using Include&gt;): its types work in pages' code (Side.Right...) but Razor
    /// doesn't match tags against it, so its components don't collide with the copied ones.
    /// </summary>
    public void AddGlobalUsing(string ns)
    {
        var xml = File.ReadAllText(FilePath);
        if (xml.Contains($"<Using Include=\"{ns}\"", StringComparison.Ordinal))
        {
            return;
        }
        var index = xml.LastIndexOf("</Project>", StringComparison.Ordinal);
        xml = xml[..index] + $"  <ItemGroup>\n    <Using Include=\"{ns}\" />\n  </ItemGroup>\n\n" + xml[index..];
        File.WriteAllText(FilePath, xml);
        Console.WriteLine($"  added a global using for {ns} to {Path.GetFileName(FilePath)}");
    }

    public void RegisterTailwindWatcher()
    {
        var program = Full("Program.cs");
        var source = File.Exists(program) ? File.ReadAllText(program) : "";
        if (source.Contains("AddTailwindWatcher", StringComparison.Ordinal))
        {
            return;
        }
        var match = BuilderAssignment.Match(source);
        if (!match.Success)
        {
            Console.WriteLine("  ! add 'builder.Services.AddTailwindWatcher();' to Program.cs yourself (couldn't find the builder)");
            return;
        }
        var insert = $"\n// Development only: recompiles Tailwind as you edit, so hot reload shows new classes.\n{match.Groups[1].Value}.Services.AddTailwindWatcher();\n";
        File.WriteAllText(program, source.Insert(match.Index + match.Length, insert));
        Console.WriteLine("  registered TailwindWatcher in Program.cs");
    }

    /// <summary>
    /// Links a stylesheet from wwwroot/index.html, a standalone WebAssembly app's page.
    /// A Blazor Web App's <c>App.razor</c> links <c>app.css</c> already.
    /// </summary>
    public void LinkStylesheetInIndexHtml(string href)
    {
        var index = Full("wwwroot/index.html");
        if (!File.Exists(index))
        {
            return;
        }
        var html = File.ReadAllText(index);
        if (html.Contains($"href=\"{href}\"", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        var head = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        if (head < 0)
        {
            Console.WriteLine($"  ! add <link rel=\"stylesheet\" href=\"{href}\" /> to wwwroot/index.html yourself (no </head> found)");
            return;
        }
        // Indented like the line before </head>.
        var lineStart = html.LastIndexOf('\n', head) + 1;
        var indent = html[lineStart..head];
        var newline = html.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        html = html[..head] + $"    <link rel=\"stylesheet\" href=\"{href}\" />{newline}{indent}" + html[head..];
        File.WriteAllText(index, html);
        Console.WriteLine($"  linked {href} in wwwroot/index.html");
    }

    /// <summary>The <c>_Imports.razor</c> the components' <c>@using</c> goes in (<c>Components/</c> first), even if it doesn't exist yet.</summary>
    public string ImportsFile => ImportsCandidates.Select(Full).FirstOrDefault(File.Exists) ?? Full(ImportsCandidates[0]);

    public void AddRazorUsings(params string[] namespaces)
    {
        var imports = ImportsFile;
        var text = Exists(imports) ? ReadText(imports) : "";
        var lines = text.Split('\n').Select(line => line.TrimEnd()).ToHashSet(StringComparer.Ordinal);
        var missing = namespaces.Where(n => !lines.Contains($"@using {n}")).ToList();
        if (missing.Count == 0)
        {
            return;
        }
        var prefix = text.Length == 0 || text.EndsWith('\n') ? "" : "\n";
        var added = prefix + string.Concat(missing.Select(n => $"@using {n}\n"));
        if (Preview is not null)
        {
            Preview.Write(imports, text + added, overwrite: true, merged: true);
            return;
        }
        File.AppendAllText(imports, added);
        Console.WriteLine($"  added @using {string.Join(", ", missing)} to {OutputPrefix}{RelativePathTo(imports)}");
    }

    /// <summary>Adds the package unless the project references it already. Without a version, NuGet picks the latest.</summary>
    public void EnsurePackage(string id, string? version)
    {
        // A PackageReference specifically: init's <Using Include="Blazix.Primitives" /> names it too.
        var reference = new Regex($"""
            <PackageReference\s[^>]*Include\s*=\s*"{Regex.Escape(id)}"
            """, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        if (reference.IsMatch(File.ReadAllText(FilePath)))
        {
            return;
        }
        if (Preview is not null)
        {
            Preview.AddPackage(id, version);
            return;
        }
        Console.WriteLine($"  adding package {(version is null ? id : $"{id} {version}")}...");
        var manualStep = $"  ! couldn't add {id}; run{(OutputPrefix.Length > 0 ? $" in {Name}" : "")}: dotnet add package {id}{(version is null ? "" : $" --version {version}")}";
        string[] arguments = ["add", FilePath, "package", id, .. version is null ? Array.Empty<string>() : ["--version", version]];
        var (added, output) = RunDotnet(arguments);
        if (added)
        {
            return;
        }
        Console.WriteLine(manualStep);
        if (output.Length > 0)
        {
            Console.WriteLine(output);
        }
    }

    /// <summary>Runs dotnet, and says whether it worked and, when it didn't, what it printed.</summary>
    public static (bool Succeeded, string Output) RunDotnet(params string[] arguments)
    {
        if (FindDotnet() is not { } dotnet)
        {
            return (false, "");
        }
        var start = new ProcessStartInfo(dotnet, arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        if (process.ExitCode == 0)
        {
            return (true, "");
        }
        return (false, error.Result.Length > 0 ? error.Result : output.Result);
    }

    /// <summary>
    /// The dotnet executable by absolute path, so nothing earlier on PATH can stand in for it:
    /// <c>DOTNET_HOST_PATH</c> when set, otherwise the installation whose runtime is running this tool
    /// (it lives in &lt;dotnet root&gt;/shared/Microsoft.NETCore.App/&lt;version&gt;/).
    /// </summary>
    private static string? FindDotnet()
    {
        var hostPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (File.Exists(hostPath))
        {
            return hostPath;
        }
        var root = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
        var dotnet = Path.Combine(root, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        return File.Exists(dotnet) ? dotnet : null;
    }

    /// <summary>The absolute path of a file in the project.</summary>
    public string FullPath(string relative) => Full(relative);

    private string Full(string relative) => Path.GetFullPath(Path.Combine(Directory, relative));

    [GeneratedRegex(@"<RootNamespace>\s*([^<\s]+)\s*</RootNamespace>", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RootNamespaceElement { get; }

    [GeneratedRegex(@"<TargetFramework>\s*([^<\s]+)\s*</TargetFramework>", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TargetFrameworkElement { get; }

    [GeneratedRegex(@"<PackageId>\s*([^<\s]+)\s*</PackageId>", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PackageIdElement { get; }

    [GeneratedRegex(@"<AssemblyName>\s*([^<\s]+)\s*</AssemblyName>", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AssemblyNameElement { get; }

    [GeneratedRegex(@"<TailwindSources>([^<]*)</TailwindSources>", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TailwindSourcesElement { get; }

    [GeneratedRegex("""
        <Project\s+Sdk\s*=\s*"Microsoft\.NET\.Sdk\.Razor"
        """, RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RazorSdk { get; }

    [GeneratedRegex(@"[^\p{L}\p{Nd}_]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NonIdentifierChar { get; }

    [GeneratedRegex("""
        <Project\s+Sdk\s*=\s*"Microsoft\.NET\.Sdk\.BlazorWebAssembly"
        """, RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WebAssemblySdk { get; }

    [GeneratedRegex("""
        <ProjectReference\s[^>]*Include\s*=\s*"([^"]+)"
        """, RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ProjectReferenceElement { get; }

    [GeneratedRegex(@"^.*\b(\w+)\s*=\s*WebApplication\.CreateBuilder\([^)]*\);[^\n]*\n", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BuilderAssignment { get; }
}
