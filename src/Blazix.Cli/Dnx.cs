using System.Reflection;

namespace Blazix.Cli;

/// <summary>The commands messages tell people to run.</summary>
internal static class Dnx
{
    /// <summary>This CLI's version: 1.0.0, or 1.0.0-rc.1 for a prerelease.</summary>
    public static string Version { get; } = typeof(Dnx).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>
    /// The tool as dnx takes it. dnx runs the latest stable version of a name alone, so a prerelease's commands say its version:
    /// they'd run an older CLI otherwise.
    /// </summary>
    public static string Tool { get; } = Version.Contains('-', StringComparison.Ordinal) ? $"Blazix.Cli@{Version}" : "Blazix.Cli";

    /// <summary>
    /// <c>dnx Blazix.Cli</c> with these arguments, after <c>--</c> when one starts with an @, as in @acme/button: dnx would
    /// otherwise look for a file of arguments called acme/button. The installed tool, <c>dotnet blazix</c>, needs no <c>--</c>.
    /// </summary>
    public static string Command(string args) => $"dnx {Tool} {(args.Contains(" @", StringComparison.Ordinal) ? "-- " : "")}{args}";
}
