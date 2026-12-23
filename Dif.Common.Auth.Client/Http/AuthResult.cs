namespace Dif.Common.Auth.Client.Http;

using System.Net;

/// <summary>
/// The outcome of a call to an account route. A refusal is returned rather than thrown, so a screen can show a precise message. A network
/// failure is still an <see cref="HttpRequestException"/>.
/// </summary>
/// <param name="StatusCode">The HTTP status of the answer.</param>
/// <param name="Message">The message of the server for a refusal, when it gave one.</param>
/// <param name="FieldErrors">The validation messages by field name of the server.</param>
public record AuthResult(HttpStatusCode StatusCode, string? Message, IReadOnlyDictionary<string, string[]> FieldErrors)
{
    public bool IsSuccess => (int)StatusCode is >= 200 and < 300;

    /// <summary>True when the server refused the content of the request (400).</summary>
    public bool IsValidationFailure => StatusCode == HttpStatusCode.BadRequest;
}

/// <summary>The outcome of a call that returns a value on success.</summary>
/// <param name="Value">The value on success, null for a refusal.</param>
public sealed record AuthResult<T>(HttpStatusCode StatusCode, T? Value, string? Message, IReadOnlyDictionary<string, string[]> FieldErrors)
    : AuthResult(StatusCode, Message, FieldErrors);
