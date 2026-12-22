using System.Net;
using System.Text.Json;

namespace Dif.Common.AiHarness.Client.Http;

/// <summary>Reads the error body of a failed answer: the safe message, the field errors and the machine code. Never throws.</summary>
internal static class AiHttpFailures
{
    internal static readonly IReadOnlyDictionary<string, string[]> NoFieldErrors =
        new Dictionary<string, string[]>(StringComparer.Ordinal);

    /// <summary>The unreachable result of a call that got no answer.</summary>
    internal static AiApiResult Unreachable() =>
        new(HttpStatusCode.ServiceUnavailable, null, NoFieldErrors, AiApiErrorCodes.Unreachable);

    internal static AiApiResult<T> Unreachable<T>() =>
        new(HttpStatusCode.ServiceUnavailable, default, null, NoFieldErrors, AiApiErrorCodes.Unreachable);

    internal static async Task<Failure> ReadAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var raw = response.Content is null ? string.Empty : await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new Failure(null, NoFieldErrors, null);
        }

        try
        {
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new Failure(null, NoFieldErrors, null);
            }

            var message = FirstString(root, "message", "detail", "title");
            var code = FirstString(root, "code", "errorCode");
            var fieldErrors = new Dictionary<string, string[]>(StringComparer.Ordinal);
            if (TryGetProperty(root, "errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in errors.EnumerateObject())
                {
                    fieldErrors[property.Name] = Messages(property.Value);
                }
            }

            return new Failure(message, fieldErrors, code);
        }
        catch (JsonException)
        {
            return new Failure(null, NoFieldErrors, null);
        }
    }

    internal readonly record struct Failure(string? Message, IReadOnlyDictionary<string, string[]> FieldErrors, string? Code);

    private static string[] Messages(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString() ?? string.Empty).ToArray(),
        JsonValueKind.String => [value.GetString() ?? string.Empty],
        _ => [],
    };

    private static string? FirstString(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryGetProperty(root, name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        return null;
    }

    private static bool TryGetProperty(JsonElement root, string name, out JsonElement value)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
