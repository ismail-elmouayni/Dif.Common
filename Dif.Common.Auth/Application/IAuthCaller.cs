namespace Dif.Common.Auth.Application;

/// <summary>The caller of the current request, read from its access token.</summary>
public interface IAuthCaller
{
    bool IsAuthenticated { get; }

    /// <summary>The account identifier (<c>sub</c>).</summary>
    string? Subject { get; }

    string? Email { get; }

    /// <summary>The sign-in the access token belongs to. Two sign-ins of the same account have different values.</summary>
    string? AuthorizationId { get; }
}
