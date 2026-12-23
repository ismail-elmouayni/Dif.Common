namespace Dif.Common.Auth.Application;

using FluentResults;

/// <summary>
/// Port over ASP.NET Core Identity credential management and OpenIddict token revocation. Implemented in Infrastructure;
/// Application must not reference the framework packages directly.
/// </summary>
public interface IAuthAccountService
{
    Task<Result<IdentityRegistrationOutcome>> RegisterAsync(string email, string password, string? displayName, CancellationToken cancellationToken);

    Task<Result> ConfirmEmailAsync(string userId, string token, CancellationToken cancellationToken);

    Task<Result<PasswordResetRequestOutcome>> RequestPasswordResetAsync(string email, CancellationToken cancellationToken);

    /// <summary>Resets the password and returns the registered address of the account, which is where the change notice goes.</summary>
    Task<Result<string>> ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken);

    Task<Result> ChangePasswordAsync(string identityProviderSubject, string currentPassword, string newPassword, CancellationToken cancellationToken);

    Task<Result> SignOutAsync(string identityProviderSubject, CancellationToken cancellationToken);
}
