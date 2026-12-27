using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blazix.Cli.Registries;

/// <summary>What the CLI fetches from other registries, over https and within limits.</summary>
internal static class RegistryHttp
{
    private const int MaxBytes = 5 * 1024 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>The tests' own responses, instead of the network.</summary>
    internal static HttpMessageHandler? Handler { get; set; }

    private static readonly Lazy<HttpClient> Network = new(() => Client(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }));

    private static HttpClient Client(HttpMessageHandler handler) => new(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>The text at the URL. A response that isn't a success throws <see cref="RegistryHttpException"/>.</summary>
    public static string Get(Uri url, string accept)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Accept", accept);
        request.Headers.Add("User-Agent", "blazix");
        // Said without the query, which can hold a token.
        var shown = new ItemAddress.Url(url).ToString();
        try
        {
            var client = Handler is { } handler ? Client(handler) : Network.Value;
            using var response = client.Send(request, HttpCompletionOption.ResponseHeadersRead);
            var text = StrictUtf8.GetString(ReadBody(response, shown)).TrimStart('\uFEFF');
            return response.IsSuccessStatusCode ? text : throw new RegistryHttpException(response.StatusCode, Explain(response.StatusCode, shown, text));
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

    private static byte[] ReadBody(HttpResponseMessage response, string shown)
    {
        using var body = response.Content.ReadAsStream();
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        for (var read = body.Read(buffer); read > 0; read = body.Read(buffer))
        {
            copy.Write(buffer, 0, read);
            if (copy.Length > MaxBytes)
            {
                throw new CliException($"{shown} is over {MaxBytes / 1024 / 1024} MB, too big for a registry's file");
            }
        }
        return copy.ToArray();
    }

    // The fields shadcn's CLI reads what a registry says from.
    private static readonly string[] MessageKeys = ["detail", "message", "error"];

    private static string Explain(HttpStatusCode status, string shown, string body)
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
            HttpStatusCode.NotFound or HttpStatusCode.Gone => $"there's nothing at {shown}.{said}",
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => $"{shown} needs you to sign in, which blazix can't do yet.{said}",
            _ => $"{shown} answered {(int)status}.{said}",
        };
    }
}

internal sealed class RegistryHttpException(HttpStatusCode status, string message) : CliException(message)
{
    public HttpStatusCode Status => status;
}
