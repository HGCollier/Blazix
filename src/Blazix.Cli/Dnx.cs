namespace Blazix.Cli;

/// <summary>The commands messages tell people to run.</summary>
internal static class Dnx
{
    /// <summary>
    /// <c>dnx Blazix.Cli</c> with these arguments, after <c>--</c> when one starts with an @, as in @acme/button: dnx would
    /// otherwise look for a file of arguments called acme/button. The installed tool, <c>dotnet blazix</c>, needs no <c>--</c>.
    /// </summary>
    public static string Command(string args) => $"dnx Blazix.Cli {(args.Contains(" @", StringComparison.Ordinal) ? "-- " : "")}{args}";
}
