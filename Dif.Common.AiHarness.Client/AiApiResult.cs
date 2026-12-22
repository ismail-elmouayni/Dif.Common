using System.Net;

namespace Dif.Common.AiHarness.Client;

/// <summary>
/// Outcome of a call to the harness API that the UI branches on: success, 400 field errors, 401/403/404/409, or a server that could not be reached.
/// Failures are returned, never thrown, so the screens show a precise message without try/catch noise.
/// </summary>
/// <typeparam name="T">The payload on success.</typeparam>
/// <param name="StatusCode">The HTTP status of the answer; <see cref="HttpStatusCode.ServiceUnavailable"/> with <see cref="AiApiErrorCodes.Unreachable"/> when no answer came.</param>
/// <param name="Value">The payload on success; null on failure.</param>
/// <param name="Message">The server's safe message for a failure, when present.</param>
/// <param name="FieldErrors">Validation messages keyed by the server's field name (400 responses).</param>
/// <param name="ErrorCode">The machine code of the failure (a stable snake_case value), or null.</param>
public sealed record AiApiResult<T>(
    HttpStatusCode StatusCode,
    T? Value,
    string? Message,
    IReadOnlyDictionary<string, string[]> FieldErrors,
    string? ErrorCode = null)
{
    public bool IsSuccess => (int)StatusCode is >= 200 and < 300;

    /// <summary>True when the caller is not authenticated (401).</summary>
    public bool IsUnauthorized => StatusCode == HttpStatusCode.Unauthorized;

    /// <summary>True when the caller is authenticated but may not do this (403).</summary>
    public bool IsForbidden => StatusCode == HttpStatusCode.Forbidden;

    /// <summary>True when the API rejected the request content (400).</summary>
    public bool IsValidationFailure => StatusCode == HttpStatusCode.BadRequest;

    /// <summary>True when the request conflicts with the current state (409).</summary>
    public bool IsConflict => StatusCode == HttpStatusCode.Conflict;

    /// <summary>True when the target does not exist or is no longer available (404).</summary>
    public bool IsNotFound => StatusCode == HttpStatusCode.NotFound;

    /// <summary>True when no answer was received (network failure or timeout of the client). The real state must then be read again.</summary>
    public bool IsUnreachable => ErrorCode == AiApiErrorCodes.Unreachable;
}

/// <summary>Outcome of a call without payload (204 No Content on success). Same classification helpers as <see cref="AiApiResult{T}"/>.</summary>
public sealed record AiApiResult(
    HttpStatusCode StatusCode,
    string? Message,
    IReadOnlyDictionary<string, string[]> FieldErrors,
    string? ErrorCode = null)
{
    public bool IsSuccess => (int)StatusCode is >= 200 and < 300;

    public bool IsUnauthorized => StatusCode == HttpStatusCode.Unauthorized;

    public bool IsForbidden => StatusCode == HttpStatusCode.Forbidden;

    public bool IsValidationFailure => StatusCode == HttpStatusCode.BadRequest;

    public bool IsConflict => StatusCode == HttpStatusCode.Conflict;

    public bool IsNotFound => StatusCode == HttpStatusCode.NotFound;

    public bool IsUnreachable => ErrorCode == AiApiErrorCodes.Unreachable;
}

/// <summary>Machine codes the client adds to its own results (the server sends its codes in the same member).</summary>
public static class AiApiErrorCodes
{
    /// <summary>No answer came: a network failure or the client's own timeout.</summary>
    public const string Unreachable = "unreachable";
}
