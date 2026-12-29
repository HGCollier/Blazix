using System.Reflection;

namespace Blazix.Docs.Components.Docs;

/// <summary>
/// Choices the reader makes once for the whole site: how to run the CLI, whether the
/// installation steps show the command or the manual steps, and how the primitives' examples are styled. Every
/// block that shows them follows along.
/// </summary>
internal sealed class DocsConfig
{
    /// <summary>The version the docs are for: 1.0.0, or 1.0.0-rc.1 for a prerelease.</summary>
    public static string Version { get; } =
        typeof(DocsConfig).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    public static bool IsPrerelease { get; } = Version.Contains('-', StringComparison.Ordinal);

    /// <summary>
    /// The CLI as dnx takes it. dnx and NuGet pick the latest stable version for a name alone, so while the docs are for a
    /// prerelease, their commands say its version.
    /// </summary>
    public static string Tool { get; } = IsPrerelease ? $"Blazix.Cli@{Version}" : "Blazix.Cli";

    /// <summary>What goes after the name of one of Blazix's packages in dotnet's commands: the version, for a prerelease.</summary>
    private static string VersionOption { get; } = IsPrerelease ? $" --version {Version}" : "";

    /// <summary>The command that adds one of Blazix's packages.</summary>
    public static string AddPackage(string id) => $"dotnet add package {id}{VersionOption}";

    /// <summary>The command that installs the CLI in the repo's tool manifest.</summary>
    public static string InstallTool { get; } = $"dotnet tool install Blazix.Cli{VersionOption}";

    /// <summary>"dnx" (run the tool without installing it) or "dotnet" (a tool installed in the repo's manifest).</summary>
    public string Runner { get; private set; } = "dnx";

    /// <summary>"cli" or "manual".</summary>
    public string InstallationType { get; private set; } = "cli";

    /// <summary>"css" (a plain stylesheet) or "tailwind": how the primitives' examples are styled.</summary>
    public string StylingMethod { get; private set; } = "css";

    public event Action? Changed;

    public void SetStylingMethod(string? method)
    {
        if (method is null || method == StylingMethod)
        {
            return;
        }
        StylingMethod = method;
        Changed?.Invoke();
    }

    public void SetRunner(string? runner)
    {
        if (runner is null || runner == Runner)
        {
            return;
        }
        Runner = runner;
        Changed?.Invoke();
    }

    public void SetInstallationType(string? type)
    {
        if (type is null || type == InstallationType)
        {
            return;
        }
        InstallationType = type;
        Changed?.Invoke();
    }

    /// <summary>
    /// A CLI command ("add button") as the chosen runner writes it. dnx takes an argument that starts with an @ for a file of
    /// arguments, and one with a dash for an option of its own, unless the command comes after --.
    /// </summary>
    public static string Command(string runner, string args)
    {
        if (runner == "dotnet")
        {
            return $"dotnet blazix {args}";
        }
        var separator = args.StartsWith('-') || args.Contains(" @", StringComparison.Ordinal) ? "-- " : "";
        return $"dnx {Tool} {separator}{args}";
    }
}
