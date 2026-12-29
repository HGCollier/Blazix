using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blazix.Cli;

/// <summary>An AI tool that starts MCP servers, and how a project tells it to: shadcn's clients.</summary>
/// <param name="Name">What <c>--client</c> takes.</param>
/// <param name="Label">The tool's name, for messages.</param>
/// <param name="ConfigPath">Its project configuration file, from the folder it opens.</param>
/// <param name="Next">What the person does after init.</param>
internal sealed record McpClient(string Name, string Label, string ConfigPath, string Next)
{
    private const string ServerName = "blazix";

    /// <summary>
    /// The command each client starts. <c>dotnet dnx</c> rather than <c>dnx</c>: on Windows that's dnx.cmd, which a client
    /// that starts servers without a shell can't run.
    /// </summary>
    private const string Command = "dotnet";

    private static readonly string[] Arguments = ["dnx", "-y", Dnx.Tool, "mcp"];

    public static IReadOnlyList<McpClient> All { get; } =
    [
        new("claude", "Claude Code", ".mcp.json", "Restart Claude Code in this folder and approve the blazix server. /mcp shows whether it's connected."),
        new("cursor", "Cursor", ".cursor/mcp.json", "Open this folder in Cursor and turn on the blazix server in its MCP settings."),
        new("vscode", "VS Code", ".vscode/mcp.json", "Open this folder in VS Code, open .vscode/mcp.json and click Start above the server. Visual Studio reads the same file."),
        new("codex", "Codex", ".codex/config.toml", "Restart Codex in this folder. It reads the file only in projects you've trusted."),
        new("opencode", "OpenCode", "opencode.json", "Restart OpenCode in this folder."),
    ];

    public static McpClient Find(string name) =>
        All.FirstOrDefault(client => client.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new CliException($"unknown client '{name}'. Available: {string.Join(", ", All.Select(client => client.Name))}");

    /// <summary>Adds the server to the client's configuration in <paramref name="directory"/>, and leaves the rest of the file alone.</summary>
    /// <param name="project">The project the server answers for, from that folder, or null for the one it finds there.</param>
    /// <returns>The file, and what was done to it: created, updated or kept.</returns>
    public (string File, string Change) Configure(string directory, string? project)
    {
        string[] args = project is null ? Arguments : [.. Arguments, "--project", project];
        return Name == "codex" ? ConfigureToml(directory, args) : ConfigureJson(directory, args);
    }

    private (string File, string Change) ConfigureJson(string directory, string[] args)
    {
        // OpenCode reads either name, and the project may have the one with comments already.
        var file = Name == "opencode" && File.Exists(Path.Combine(directory, "opencode.jsonc")) ? "opencode.jsonc" : ConfigPath;
        var path = Path.Combine(directory, file);
        var exists = File.Exists(path);
        var (section, server) = Name switch
        {
            "vscode" => ("servers", Stdio(args)),
            "opencode" => ("mcp", new JsonObject { ["type"] = "local", ["command"] = Strings([Command, .. args]), ["enabled"] = true }),
            _ => ("mcpServers", Stdio(args)),
        };

        var config = exists ? Read(path, file, section, server) : [];
        if (!exists && Name == "opencode")
        {
            config["$schema"] = "https://opencode.ai/config.json";
        }
        if (config[section] is not JsonObject servers)
        {
            if (config[section] is not null)
            {
                throw new CliException($"{file}'s \"{section}\" isn't an object, so the server can't go in it");
            }
            config[section] = servers = [];
        }
        if (JsonNode.DeepEquals(servers[ServerName], server))
        {
            return (file, "kept");
        }
        servers[ServerName] = server;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, config.ToJsonString(Commands.RegistryJson) + "\n");
        return (file, exists ? "updated" : "created");
    }

    /// <summary>The configuration that's there. One with comments isn't rewritten, which would drop them.</summary>
    private static JsonObject Read(string path, string file, string section, JsonObject server)
    {
        var text = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }
        try
        {
            return JsonNode.Parse(text) as JsonObject ?? throw new CliException($"{file} isn't a JSON object, so the server can't go in it");
        }
        catch (JsonException)
        {
            var entry = new JsonObject { [ServerName] = server.DeepClone() }.ToJsonString(Commands.RegistryJson);
            throw new CliException($"{file} has comments, or isn't valid JSON, so it was left as it is. Add this to its \"{section}\":\n\n{entry}\n");
        }
    }

    private (string File, string Change) ConfigureToml(string directory, string[] args)
    {
        var path = Path.Combine(directory, ConfigPath);
        var exists = File.Exists(path);
        var text = exists ? File.ReadAllText(path) : "";
        // JSON strings are TOML's basic strings too. Codex gives a server 10 seconds to start, which the first download can pass.
        var table = $"""
            [mcp_servers.{ServerName}]
            command = "{Command}"
            args = [{string.Join(", ", args.Select(arg => JsonValue.Create(arg).ToJsonString(Commands.RegistryJson)))}]
            startup_timeout_sec = 60

            """.ReplaceLineEndings("\n");
        if (text.ReplaceLineEndings("\n").Contains(table, StringComparison.Ordinal))
        {
            return (ConfigPath, "kept");
        }
        if (text.Contains($"mcp_servers.{ServerName}", StringComparison.Ordinal))
        {
            throw new CliException($"{ConfigPath} already has a {ServerName} server, so it was left as it is. To replace it, use:\n\n{table}");
        }
        if (text.Length > 0)
        {
            text = text.TrimEnd() + "\n\n";
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text + table);
        return (ConfigPath, exists ? "updated" : "created");
    }

    private static JsonObject Stdio(string[] args) => new() { ["command"] = Command, ["args"] = Strings(args) };

    private static JsonArray Strings(string[] values) => new([.. values.Select(value => (JsonNode)value)]);
}
