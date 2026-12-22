using System.Net;
using System.Text.Json.Nodes;
using Blazix.Cli.Registries;

// The commands write to the console and work in the current folder, which every test shares.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace Blazix.Cli.Tests;

/// <summary>A temporary folder, which is the current one while the test runs, and what the CLI printed.</summary>
public abstract class CliTest : IDisposable
{
    private readonly string _previous = Directory.GetCurrentDirectory();
    private readonly TextWriter _console = Console.Out;
    private readonly StringWriter _output = new();

    protected CliTest()
    {
        Root = Directory.CreateTempSubdirectory("blazix-tests-").FullName;
        Directory.SetCurrentDirectory(Root);
        Console.SetOut(_output);
        Web = new FakeWeb();
        RegistryHttp.Handler = Web;
    }

    protected string Root { get; }

    internal FakeWeb Web { get; }

    protected string Output => _output.ToString().ReplaceLineEndings("\n");

    protected void Write(string path, string content)
    {
        var full = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
    }

    protected string Read(string path) => File.ReadAllText(Path.Combine(Root, path)).ReplaceLineEndings("\n");

    protected JsonObject ReadJson(string path) => JsonNode.Parse(Read(path))!.AsObject();

    protected bool Exists(string path) => File.Exists(Path.Combine(Root, path));

    /// <summary>An app as init of 0.12.0 left it, with one component added.</summary>
    protected void WriteApp()
    {
        Write("Shop.csproj", """<Project Sdk="Microsoft.NET.Sdk.Web"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""");
        Write("Program.cs", "var builder = WebApplication.CreateBuilder(args);\nbuilder.Services.AddRazorComponents().AddInteractiveServerComponents();\n");
        Write("Components/_Imports.razor", "@using Shop.Components\n@using Shop.Components.UI\n");
        Write("Components/Pages/Home.razor", "@page \"/\"\n");
        Write("Components/UI/Label/Label.razor", "@namespace Shop.Components.UI\nmy own label\n");
        Write("Styles/theme.css", Registry.Read("Setup/theme.css"));
        Write("Styles/app.css", "/* Compiled by Tailwind.targets. */\n@import \"tailwindcss\" source(\"..\");\n@import \"./theme.css\";\n@source not \"../bin\";\n");
        Write("blazix.json", """
            {
              "namespace": "Shop.Components.UI",
              "componentsDir": "Components/UI",
              "version": "0.12.0",
              "style": "nova",
              "rtl": false,
              "iconLibrary": "lucide",
              "baseColor": "neutral",
              "menuAccent": "subtle",
              "menuColor": "default",
              "installed": {
                "label": "0.12.0"
              }
            }
            """);
    }

    internal static int Add(params string[] args) => Commands.Add(Options.Parse([.. args, "--skip-package"]), "0.13.0");

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    // Sonar wants the whole dispose pattern on a class others inherit.
    // ReSharper disable once VirtualMemberNeverOverridden.Global
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }
        RegistryHttp.Handler = null;
        Console.SetOut(_console);
        Directory.SetCurrentDirectory(_previous);
        Directory.Delete(Root, recursive: true);
        _output.Dispose();
        Web.Dispose();
    }
}

/// <summary>The web the CLI sees: the responses a test gives it, and 404 for the rest.</summary>
internal sealed class FakeWeb : HttpMessageHandler
{
    private readonly Dictionary<string, (HttpStatusCode Status, string Body)> _pages = [];

    public List<string> Requests { get; } = [];

    public void Serve(string url, string body, HttpStatusCode status = HttpStatusCode.OK) => _pages[url] = (status, body);

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.AbsoluteUri;
        lock (Requests)
        {
            Requests.Add(url);
        }
        var (status, body) = _pages.GetValueOrDefault(url, (HttpStatusCode.NotFound, "404: Not Found"));
        return new HttpResponseMessage(status) { Content = new StringContent(body) };
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(Send(request, cancellationToken));
}
