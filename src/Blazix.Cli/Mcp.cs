using System.ComponentModel;
using System.Reflection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Blazix.Cli;

/// <summary>
/// shadcn's mcp: a Model Context Protocol server over standard input and output, which lets AI tools find components, read
/// about them and add them. As shadcn's does, it only reads. To add, it gives the command for the AI tool to run, so the
/// tool's own permissions decide what's written.
/// </summary>
internal static partial class Commands
{
    private const string McpInstructions = """
        Blazix is shadcn/ui for Blazor: styled Razor components that its CLI copies into the project as source the user owns.
        To build UI: call get_project_info for the project's namespace, icons and render modes, search_items_in_registries for
        what fits (blocks are whole pages, such as a login page), get_docs for how to use it, and get_add_command_for_items for
        the command that adds it, which you run. Then write the Razor and go through get_audit_checklist.
        """;

    public static int Mcp(Options options, string version)
    {
        if (options.Items.Count > 0)
        {
            throw new CliException($"unknown command 'mcp {options.Items[0]}'. To set up an AI tool: blazix mcp init");
        }
        if (!Console.IsInputRedirected)
        {
            Console.Error.WriteLine($"This is an MCP server, which an AI tool starts and talks to. To set one up: dnx {Dnx.Tool} mcp init. Ctrl+C stops this one.");
        }

        // Standard output is the protocol's, which the transport writes to by itself. Anything else printed would break it.
        Console.SetOut(Console.Error);
        var tools = new McpTools(options, version);
        var serverOptions = new McpServerOptions
        {
            ServerInfo = new Implementation { Name = "blazix", Title = "Blazix", Version = version },
            ServerInstructions = McpInstructions,
            ToolCollection = [.. typeof(McpTools).GetMethods()
                .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() is not null)
                .Select(method => McpServerTool.Create(method, tools))],
        };
        RunServer(serverOptions).GetAwaiter().GetResult();
        return 0;
    }

    private static async Task RunServer(McpServerOptions options)
    {
        await using var transport = new StdioServerTransport(options);
        await using var server = McpServer.Create(transport, options);
        await server.RunAsync();
    }

    /// <summary>shadcn's mcp init: sets up an AI tool to start the server, for the folder this runs in.</summary>
    public static int McpInit(Options options)
    {
        if (options.Items.Count > 0)
        {
            throw new CliException($"mcp init takes the AI tool as an option: --client {options.Items[0]}");
        }
        var names = string.Join(", ", McpClient.All.Select(c => c.Name));
        var client = McpClient.Find(options.Client ?? AskName("Which AI tool are you using?", McpClient.All.Select(c => c.Name), null, name => name)
            ?? throw new CliException($"say which AI tool to set up, e.g. --client claude. Available: {names}"));

        var directory = Directory.GetCurrentDirectory();
        string? project = null;
        if (options.Project is not null)
        {
            // From the folder the AI tool opens, with forward slashes, so the file works on everyone's machine.
            project = Path.GetRelativePath(directory, Project.Find(options.Project, quiet: true).FilePath).Replace(Path.DirectorySeparatorChar, '/');
        }
        var (file, change) = client.Configure(directory, project);
        Console.WriteLine($"  {change} {file}");
        Console.WriteLine($"\n{client.Next}");
        Console.WriteLine("Then ask it for something, such as \"Add a login page\".");
        if (project is null)
        {
            WarnOnNoProject(options);
        }
        return 0;
    }

    /// <summary>The server finds the project as every command does, so a folder with none, or several, needs --project.</summary>
    private static void WarnOnNoProject(Options options)
    {
        try
        {
            ComponentsProject(options, quiet: true);
        }
        catch (CliException ex)
        {
            Console.WriteLine($"\nThe server won't find your project from this folder: {ex.Message}\nTo point it at one, run this again with --project <path>.");
        }
    }
}
