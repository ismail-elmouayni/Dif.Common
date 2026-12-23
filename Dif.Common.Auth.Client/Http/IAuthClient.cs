namespace Dif.Common.Auth.Client.Http;

using Dif.Common.Auth.Contracts;

/// <summary>The account routes of the authorization server that the screens call.</summary>
public interface IAuthClient
{
    /// <summary>Creates an account. The answer is the same for a new and for a known address.</summary>
    Task<AuthResult<RegisterUserResponse>> RegisterAsync(RegisterUserRequest request, CancellationToken ct = default);

    /// <summary>Confirms an address with the values of the emailed link.</summary>
    Task<AuthResult> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken ct = default);

    /// <summary>Asks for a reset link. The answer never says whether the address has an account.</summary>
    Task<AuthResult<RequestPasswordResetResponse>> RequestPasswordResetAsync(RequestPasswordResetRequest request, CancellationToken ct = default);

    /// <summary>Sets a new password with the values of the emailed link.</summary>
    Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);

    /// <summary>Revokes the tokens of the caller.</summary>
    Task<AuthResult> SignOutAsync(CancellationToken ct = default);
}
