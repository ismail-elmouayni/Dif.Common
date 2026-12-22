namespace Dif.Common.AiHarness.Providers;

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.ValueObjects;

/// <summary>
/// Shared HTTP plumbing of the provider adapters: one JSON call, the mapping of HTTP failures to <see cref="AiProviderErrorKind"/>, and small JSON
/// helpers. Messages are not carried by the exception (the user text is chosen by kind, see AiProviderFailures): a provider body is never copied into an exception message, and no header or key is ever formatted.
/// The provider's error text only goes, masked and cut short, into <see cref="AiProviderException.Diagnostic"/> for the server log.
/// </summary>
internal static class AiProviderHttp
{
    public static StringContent JsonContent(JsonNode body) =>
        new(body.ToJsonString(), Encoding.UTF8, new MediaTypeHeaderValue("application/json"));

    /// <summary>The largest provider body the harness reads (NFR Security). A larger body is refused without being parsed.</summary>
    public const int MaxResponseBytes = 2 * 1024 * 1024;

    private const int _readChunkBytes = 16 * 1024;

    /// <summary>
    /// Sends the request and returns the parsed body. Only the headers are awaited first, so a large body is never buffered before the size check.
    /// The caller disposes the document.
    /// </summary>
    public static async Task<JsonDocument> SendAsync(HttpClient http, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            throw new AiProviderException(AiProviderErrorKind.Timeout, null);
        }
        catch (HttpRequestException)
        {
            throw new AiProviderException(AiProviderErrorKind.Other, null);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var diagnostic = await DiagnosticOfAsync(request, response, cancellationToken);
                throw FromStatus((int)response.StatusCode, diagnostic);
            }

            var body = await ReadCappedAsync(response, cancellationToken);
            try
            {
                return JsonDocument.Parse(body);
            }
            catch (JsonException)
            {
                throw new AiProviderException(AiProviderErrorKind.Other, null);
            }
        }
    }

    /// <summary>Reads the body up to <see cref="MaxResponseBytes"/>. A longer body is refused with a fixed message; nothing of it is kept.</summary>
    internal static async Task<byte[]> ReadCappedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[_readChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk.AsMemory(), cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                throw new AiProviderException(AiProviderErrorKind.Other, null);
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    /// <summary>Maps an HTTP status to the error kind. 401 and 403 are a refused key; 404 on a model is an unknown model; 5xx and 529 are overload.</summary>
    public static AiProviderException FromStatus(int statusCode, string? diagnostic = null) => statusCode switch
    {
        401 or 403 => new AiProviderException(AiProviderErrorKind.Auth, null, diagnostic),
        404 => new AiProviderException(AiProviderErrorKind.ModelNotFound, null, diagnostic),
        429 => new AiProviderException(AiProviderErrorKind.RateLimited, null, diagnostic),
        >= 500 => new AiProviderException(AiProviderErrorKind.Overloaded, null, diagnostic),
        _ => new AiProviderException(AiProviderErrorKind.Other, null, diagnostic),
    };

    /// <summary>The longest provider error body read for the diagnostic, and the longest provider error text kept in it.</summary>
    private const int _maxDiagnosticBodyBytes = 8 * 1024;

    private const int _maxDiagnosticTextLength = 400;

    private static readonly string[] _secretHeaders = ["x-goog-api-key", "x-api-key", "Authorization"];

    /// <summary>
    /// Log-only text of a failed call: the HTTP status and the provider's <c>error.message</c> (all three providers use that shape), or the start of
    /// the body when it is not JSON. Every secret header value of the request is masked, and the text is cut short. Reading it never throws.
    /// </summary>
    internal static async Task<string> DiagnosticOfAsync(HttpRequestMessage request, HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var status = $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}".TrimEnd();
        string text;
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var buffer = new byte[_maxDiagnosticBodyBytes];
            var length = 0;
            int read;
            while (length < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken)) > 0)
            {
                length += read;
            }

            text = ErrorTextOf(Encoding.UTF8.GetString(buffer, 0, length));
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or InvalidOperationException)
        {
            text = string.Empty;
        }

        text = Mask(request, text);
        if (text.Length > _maxDiagnosticTextLength)
        {
            text = string.Concat(text.AsSpan(0, _maxDiagnosticTextLength), "…");
        }

        return text.Length == 0 ? status : $"{status} : {text}";
    }

    private static string ErrorTextOf(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (IsObject(root) && root.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.String)
                {
                    return error.GetString() ?? string.Empty;
                }

                var message = ReadString(error, "message");
                var code = ReadString(error, "status") is { Length: > 0 } providerStatus ? providerStatus : ReadString(error, "type");
                return code.Length == 0 ? message : $"[{code}] {message}";
            }
        }
        catch (JsonException)
        {
            // Not JSON: the start of the body is kept as it is.
        }

        return body.ReplaceLineEndings(" ").Trim();
    }

    private static string Mask(HttpRequestMessage request, string text)
    {
        foreach (var header in _secretHeaders)
        {
            if (!request.Headers.TryGetValues(header, out var values))
            {
                continue;
            }

            foreach (var value in values)
            {
                var secret = value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? value["Bearer ".Length..] : value;
                if (secret.Length > 0)
                {
                    text = text.Replace(secret, "[clé masquée]", StringComparison.Ordinal);
                }
            }
        }

        return text;
    }

    /// <summary>Tool arguments as an object. Malformed arguments become an empty object: the executor validates them against the schema.</summary>
    public static JsonObject ParseObject(string json)
    {
        try
        {
            return JsonNode.Parse(json) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }

    private static bool IsObject(JsonElement element) => element.ValueKind == JsonValueKind.Object;

    public static string ReadString(JsonElement element, string name) =>
        IsObject(element) && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    public static string RawOrEmptyObject(JsonElement element, string name) =>
        IsObject(element) && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object ? value.GetRawText() : "{}";

    public static long ReadLong(JsonElement element, string name) =>
        IsObject(element) && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : 0;

    public static IEnumerable<JsonElement> Items(JsonElement element, string name) =>
        IsObject(element) && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];
}
