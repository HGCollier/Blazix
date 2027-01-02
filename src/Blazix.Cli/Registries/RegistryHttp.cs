using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blazix.Cli.Registries;

/// <summary>A file to fetch from a registry, with the keys it needs.</summary>
/// <param name="Url">Where it is, with the values of the environment variables in it.</param>
/// <param name="Shown">What messages call it: without those values, and without the query, which can hold a token.</param>
/// <param name="Headers">Headers to send, to this server alone.</param>
/// <param name="Variables">The environment variables its keys are from.</param>
internal sealed record RegistryRequest(Uri Url, string Shown, IReadOnlyDictionary<string, string> Headers, IReadOnlyList<string> Variables)
{
    /// <summary>A URL as it is, with no keys but what's in it.</summary>
    public static RegistryRequest For(Uri url) => new(url, new ItemAddress.Url(url).ToString(), new Dictionary<string, string>(), []);
}

/// <summary>What the CLI fetches from other registries, over https and within limits.</summary>
internal static class RegistryHttp
{
    public const int MaxBytes = 5 * 1024 * 1024;

    private const int MaxRedirects = 10;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // Redirects are followed here: .NET would send a registry's own headers, such as X-API-Key, along to another server.
    private static readonly HttpClient Client = new(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All, AllowAutoRedirect = false }) { Timeout = Timeout };

    /// <summary>The text at the URL. A response that isn't a success throws <see cref="RegistryHttpException"/>.</summary>
    public static string Get(Uri url, string accept) => Get(RegistryRequest.For(url), accept);

    /// <inheritdoc cref="Get(Uri, string)"/>
    public static string Get(RegistryRequest request, string accept)
    {
        var shown = request.Shown;
        try
        {
            using var response = Send(request, accept);
            var text = StrictUtf8.GetString(ReadBody(response, shown)).TrimStart('\uFEFF');
            return response.IsSuccessStatusCode ? text : throw new RegistryHttpException(response.StatusCode, Explain(response.StatusCode, request, text));
        }
        catch (HttpRequestException ex)
        {
            throw new CliException($"couldn't reach {shown}: {ex.Message}");
        }
        catch (IOException ex)
        {
            // The connection broke partway through the answer.
            throw new CliException($"couldn't read all of {shown}: {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            throw new CliException($"{shown} took too long to answer");
        }
        catch (DecoderFallbackException)
        {
            throw new CliException($"{shown} isn't text");
        }
    }

    private static HttpResponseMessage Send(RegistryRequest request, string accept)
    {
        var url = request.Url;
        for (var i = 0; i <= MaxRedirects; i++)
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, url);
            message.Headers.Add("Accept", accept);
            message.Headers.Add("User-Agent", "blazix");
            if (Origin(url) == Origin(request.Url))
            {
                AddKeys(message, request);
            }
            var response = Client.Send(message, HttpCompletionOption.ResponseHeadersRead);
            if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) || response.Headers.Location is not { } location)
            {
                return response;
            }
            response.Dispose();
            var next = new Uri(url, location);
            if (!ItemAddress.IsAllowed(next) || (url.Scheme == Uri.UriSchemeHttps && next.Scheme != Uri.UriSchemeHttps))
            {
                throw new CliException($"{request.Shown} redirects to a URL that isn't https://");
            }
            url = next;
        }
        throw new CliException($"{request.Shown} redirects too many times");
    }

    private static string Origin(Uri url) => url.GetLeftPart(UriPartial.Authority);

    private static void AddKeys(HttpRequestMessage message, RegistryRequest request)
    {
        foreach (var (name, value) in request.Headers)
        {
            // .NET's own error would print the value.
            if (value.Any(char.IsControl) || !TryAdd(message, name, value))
            {
                throw new CliException($"{request.Shown} can't be sent the header {Terminal.Clean(name)}: check its name, and that its value is one line");
            }
        }
    }

    private static bool TryAdd(HttpRequestMessage message, string name, string value)
    {
        try
        {
            message.Headers.Remove(name);
            return message.Headers.TryAddWithoutValidation(name, value);
        }
        catch (InvalidOperationException)
        {
            // Content-Type and such are a body's headers to .NET. shadcn's fetch sends them without one.
            message.Content ??= new ByteArrayContent([]);
            return message.Content.Headers.TryAddWithoutValidation(name, value);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] ReadBody(HttpResponseMessage response, string shown)
    {
        using var body = response.Content.ReadAsStream();
        return ReadAtMost(body, shown, Timeout);
    }

    /// <summary>All of the stream, or an error when it's more than a registry's file can be, or nothing comes for <paramref name="timeout"/>.</summary>
    public static byte[] ReadAtMost(Stream body, string shown, TimeSpan timeout)
    {
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        // The client's own timeout ends with the headers.
        using var stalled = new CancellationTokenSource();
        while (true)
        {
            stalled.CancelAfter(timeout);
            var read = body.ReadAsync(buffer, stalled.Token).AsTask().GetAwaiter().GetResult();
            if (read == 0)
            {
                return copy.ToArray();
            }
            copy.Write(buffer, 0, read);
            if (copy.Length > MaxBytes)
            {
                throw new CliException($"{shown} is over {MaxBytes / 1024 / 1024} MB, too big for a registry's file");
            }
        }
    }

    // The fields shadcn's CLI reads what a registry says from.
    private static readonly string[] MessageKeys = ["detail", "message", "error"];

    private static string Explain(HttpStatusCode status, RegistryRequest request, string body)
    {
        var said = "";
        try
        {
            var json = JsonNode.Parse(body) as JsonObject;
            var message = MessageKeys.Select(key => json?[key]).FirstOrDefault(node => node?.GetValueKind() == JsonValueKind.String);
            said = message is null ? "" : $" It says: {Terminal.Clean(message.GetValue<string>())}";
        }
        catch (JsonException)
        {
            // An HTML error page.
        }
        return status switch
        {
            HttpStatusCode.NotFound or HttpStatusCode.Gone => $"there's nothing at {request.Shown}.{said}",
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden when request.Variables.Count > 0 => $"{request.Shown} refused your key: check {string.Join(" and ", request.Variables)}.{said}",
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => $"{request.Shown} needs you to sign in. Give its registry a key in blazix.json: https://blazix-ui.com/docs/registry/authentication.{said}",
            _ => $"{request.Shown} answered {(int)status}.{said}",
        };
    }
}

internal sealed class RegistryHttpException(HttpStatusCode status, string message) : CliException(message)
{
    public HttpStatusCode Status => status;
}
