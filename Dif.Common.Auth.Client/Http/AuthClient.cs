namespace Dif.Common.Auth.Client.Http;

using System.Net.Http.Json;
using System.Text.Json;
using Dif.Common.Auth.Contracts;

/// <summary>Calls the account routes over the <see cref="HttpClient"/> of the host, whose base address is the authorization server.</summary>
public sealed class AuthClient(HttpClient http) : IAuthClient
{
    private static readonly IReadOnlyDictionary<string, string[]> _noFieldErrors = new Dictionary<string, string[]>();

    public async Task<AuthResult<RegisterUserResponse>> RegisterAsync(RegisterUserRequest request, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("/auth/register", request, ct);
        return await ToResultAsync<RegisterUserResponse>(response, ct);
    }

    public async Task<AuthResult> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("/auth/confirm-email", request, ct);
        return await ToResultAsync(response, ct);
    }

    public async Task<AuthResult<RequestPasswordResetResponse>> RequestPasswordResetAsync(RequestPasswordResetRequest request, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("/auth/password-reset/request", request, ct);
        return await ToResultAsync<RequestPasswordResetResponse>(response, ct);
    }

    public async Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("/auth/password-reset/confirm", request, ct);
        return await ToResultAsync(response, ct);
    }

    public async Task<AuthResult> SignOutAsync(CancellationToken ct = default)
    {
        using var response = await http.PostAsync("/auth/sign-out", content: null, ct);
        return await ToResultAsync(response, ct);
    }

    private static async Task<AuthResult<T>> ToResultAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return new AuthResult<T>(response.StatusCode, await response.Content.ReadFromJsonAsync<T>(ct), null, _noFieldErrors);
        }

        var (message, fieldErrors) = await ReadErrorAsync(response, ct);
        return new AuthResult<T>(response.StatusCode, default, message, fieldErrors);
    }

    private static async Task<AuthResult> ToResultAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return new AuthResult(response.StatusCode, null, _noFieldErrors);
        }

        var (message, fieldErrors) = await ReadErrorAsync(response, ct);
        return new AuthResult(response.StatusCode, message, fieldErrors);
    }

    /// <summary>
    /// Reads the refusals of the server: 400 <c>{ Errors: { field: [message] } }</c>, 404 and 409 <c>{ Message }</c>, and problem details
    /// (<c>detail</c>, <c>title</c>). An empty or non-JSON body gives no message.
    /// </summary>
    private static async Task<(string? Message, IReadOnlyDictionary<string, string[]> FieldErrors)> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return (null, _noFieldErrors);
        }

        try
        {
            using var document = JsonDocument.Parse(raw);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (null, _noFieldErrors);
            }

            var properties = document.RootElement.EnumerateObject().ToList();
            var message = new[] { "message", "detail", "title" }
                .Select(name => Find(properties, name))
                .FirstOrDefault(value => value is { ValueKind: JsonValueKind.String })?.GetString();
            var fieldErrors = Find(properties, "errors") is { ValueKind: JsonValueKind.Object } errors
                ? errors.EnumerateObject().GroupBy(field => field.Name, StringComparer.Ordinal).ToDictionary(field => field.Key, field => ReadMessages(field.Last().Value), StringComparer.Ordinal)
                : _noFieldErrors;
            return (message, fieldErrors);
        }
        catch (JsonException)
        {
            return (null, _noFieldErrors);
        }
    }

    private static JsonElement? Find(IEnumerable<JsonProperty> properties, string name) => properties
        .Where(property => property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        .Select(property => (JsonElement?)property.Value)
        .FirstOrDefault();

    private static string[] ReadMessages(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => [value.GetString() ?? string.Empty],
        JsonValueKind.Array => value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString() ?? string.Empty).ToArray(),
        _ => [],
    };
}
