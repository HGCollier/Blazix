using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Blazix.Cli.Registries;

/// <summary>
/// How a private GitHub repository is read, as shadcn's CLI does: with the token in GH_TOKEN or GITHUB_TOKEN, or else through
/// the GitHub CLI (<c>gh</c>), which keeps its token to itself.
/// </summary>
internal abstract partial class GitHubAccess
{
    private static readonly string[] TokenVariables = ["GH_TOKEN", "GITHUB_TOKEN"];

    /// <summary>What messages call it.</summary>
    protected abstract string Name { get; }

    /// <summary>What GitHub's API answers. A response that isn't a success throws <see cref="RegistryHttpException"/>.</summary>
    /// <param name="path">The path in the API, escaped: <c>repos/acme/ui/commits/HEAD</c>.</param>
    /// <param name="accept">The type of the answer.</param>
    protected abstract string Send(string path, string accept);

    /// <summary>The access this computer has, or null when there's neither a token nor gh.</summary>
    public static GitHubAccess? Find()
    {
        foreach (var variable in TokenVariables)
        {
            if (Environment.GetEnvironmentVariable(variable)?.Trim() is { Length: > 0 } token)
            {
                return new Token(variable, token);
            }
        }
        return FindProgram() is { } program ? new Cli(program) : null;
    }

    /// <summary>What GitHub's API answers, or null when there's nothing there that this access can see.</summary>
    public string? Get(string path, string accept)
    {
        try
        {
            return Send(path, accept);
        }
        catch (RegistryHttpException ex) when (ex.Status is HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity)
        {
            return null;
        }
        catch (RegistryHttpException ex) when (ex.Status == HttpStatusCode.Unauthorized)
        {
            throw new CliException($"GitHub refused {Name}. Sign in again with 'gh auth login', or set GH_TOKEN to a token that can read the repository");
        }
        catch (RegistryHttpException ex) when (ex.Status is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
        {
            throw new CliException($"GitHub answered {(int)ex.Status} to {Name}: it can't read the repository, or it asked too often. A token needs read access to the repository's contents");
        }
    }

    /// <summary>gh in one of PATH's folders. Not by its name alone: Windows would look in the current folder first.</summary>
    private static string? FindProgram()
    {
        var name = OperatingSystem.IsWindows() ? "gh.exe" : "gh";
        return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Select(folder => folder.Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .Select(folder => Path.Combine(folder, name))
            .FirstOrDefault(File.Exists);
    }

    private sealed class Token(string variable, string token) : GitHubAccess
    {
        protected override string Name => $"the token in {variable}";

        protected override string Send(string path, string accept)
        {
            var url = new Uri($"https://api.github.com/{path}");
            var headers = new Dictionary<string, string> { ["Authorization"] = $"Bearer {token}" };
            return RegistryHttp.Get(new RegistryRequest(url, new ItemAddress.Url(url).ToString(), headers, [variable]), accept);
        }
    }

    private sealed partial class Cli(string program) : GitHubAccess
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

        protected override string Name => "the GitHub CLI's sign-in";

        protected override string Send(string path, string accept)
        {
            var start = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false };
            foreach (var argument in new[] { "api", "--hostname", "github.com", path, "-H", $"Accept: {accept}" })
            {
                start.ArgumentList.Add(argument);
            }
            foreach (var variable in TokenVariables)
            {
                start.Environment.Remove(variable);
            }
            start.Environment["GH_PROMPT_DISABLED"] = "1";
            start.Environment["NO_COLOR"] = "1";
            try
            {
                using var process = Process.Start(start) ?? throw new CliException("couldn't run gh");
                return Read(process, path);
            }
            catch (Win32Exception ex)
            {
                throw new CliException($"couldn't run gh: {ex.Message}");
            }
        }

        private static string Read(Process process, string path)
        {
            process.StandardInput.Close();
            var timedOut = false;
            using var timer = new Timer(_ =>
            {
                timedOut = true;
                Stop(process);
            }, null, Timeout, System.Threading.Timeout.InfiniteTimeSpan);
            var errors = process.StandardError.ReadToEndAsync();
            byte[] output;
            try
            {
                output = RegistryHttp.ReadAtMost(process.StandardOutput.BaseStream, $"{path} on GitHub", System.Threading.Timeout.InfiniteTimeSpan);
            }
            catch (CliException)
            {
                Stop(process);
                throw;
            }
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw timedOut ? new CliException("GitHub took too long to answer gh. Check your connection, then try again") : Failure(errors.GetAwaiter().GetResult());
            }
            try
            {
                return RegistryHttp.StrictUtf8.GetString(output).TrimStart('\uFEFF');
            }
            catch (DecoderFallbackException)
            {
                throw new CliException($"{path} on GitHub isn't text");
            }
        }

        private static CliException Failure(string error)
        {
            if (Status.Match(error) is { Success: true } match)
            {
                return new RegistryHttpException((HttpStatusCode)int.Parse(match.Groups[1].ValueSpan, System.Globalization.CultureInfo.InvariantCulture), Terminal.Clean(error.Trim()));
            }
            return error.Contains("gh auth login", StringComparison.Ordinal)
                ? new CliException("to read a private repository, sign in with 'gh auth login', or set GH_TOKEN")
                : new CliException($"gh couldn't read from GitHub: {Terminal.Clean(error.Trim())}");
        }

        private static void Stop(Process process)
        {
            try
            {
                process.Kill();
            }
            catch (InvalidOperationException)
            {
                // It has ended.
            }
        }

        [GeneratedRegex(@"\(HTTP ([1-5]\d\d)\)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
        private static partial Regex Status { get; }
    }
}
