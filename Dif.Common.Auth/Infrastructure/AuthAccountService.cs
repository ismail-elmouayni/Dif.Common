namespace Dif.Common.Auth.Infrastructure;

using Dif.Common.ResultExtensions;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Contracts.Texts;
using Dif.Common.Auth.Domain;
using FluentResults;
using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;

/// <summary>
/// Credential and session lifecycle over <see cref="UserManager{TUser}"/>. Revocation goes through OpenIddict's managers
/// filtered by subject, so a password change, reset or sign-out ends every outstanding refresh token.
/// Messages are generic where the caller must not learn whether an account exists.
/// </summary>
public sealed class AuthAccountService(
    UserManager<AuthUser> users,
    IOpenIddictAuthorizationManager authorizations,
    IOpenIddictTokenManager tokens,
    IAuthTexts texts) : IAuthAccountService
{
    public const string InvalidConfirmationMessage = "The confirmation link is invalid or has expired.";
    public const string InvalidResetMessage = "The reset link is invalid or has expired.";
    public const string IncorrectPasswordMessage = "The current password is incorrect.";

    private const string _passwordField = "Password";
    private const string _invalidTokenCode = "InvalidToken";
    private const string _concurrencyFailureCode = "ConcurrencyFailure";
    private const string _passwordMismatchCode = "PasswordMismatch";
    private const int _maxDisplayNameLength = 256;

    public async Task<Result<IdentityRegistrationOutcome>> RegisterAsync(
        string email,
        string password,
        string? displayName,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim();
        var normalizedDisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        if (normalizedDisplayName?.Length > _maxDisplayNameLength)
        {
            return ResultExtensions.Failure<IdentityRegistrationOutcome>(
                new ValidationError(texts[AuthTextKeys.DisplayNameTooLong], "DisplayName"));
        }

        // Password policy runs before the existence check so a weak password fails the same way for every address.
        var passwordErrors = await ValidatePasswordAsync(normalizedEmail, password);
        if (passwordErrors.Count > 0)
        {
            return ResultExtensions.Failure<IdentityRegistrationOutcome>(passwordErrors);
        }

        if (await users.FindByEmailAsync(normalizedEmail) is not null)
        {
            return ResultExtensions.Success<IdentityRegistrationOutcome>(new IdentityRegistrationOutcome.AlreadyRegistered());
        }

        var user = new AuthUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            DisplayName = normalizedDisplayName,
        };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            return ResultExtensions.Failure<IdentityRegistrationOutcome>(IdentityErrors(created));
        }

        var confirmationToken = await users.GenerateEmailConfirmationTokenAsync(user);
        return ResultExtensions.Success<IdentityRegistrationOutcome>(
            new IdentityRegistrationOutcome.Created(user.Id.ToString(), confirmationToken));
    }

    public async Task<Result> ConfirmEmailAsync(string userId, string token, CancellationToken cancellationToken)
    {
        var user = Guid.TryParse(userId, out var id) ? await users.FindByIdAsync(id.ToString()) : null;
        if (user is null)
        {
            return ResultExtensions.Failure(InvalidConfirmationMessage);
        }

        var confirmed = await users.ConfirmEmailAsync(user, token);
        return confirmed.Succeeded
            ? ResultExtensions.Success()
            : ResultExtensions.Failure(InvalidConfirmationMessage);
    }

    public async Task<Result<PasswordResetRequestOutcome>> RequestPasswordResetAsync(string email, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        // Eligible = confirmed and not administratively disabled. A lockout does not make the account ineligible.
        if (user is null || !user.EmailConfirmed || user.IsDisabled)
        {
            return ResultExtensions.Success<PasswordResetRequestOutcome>(new PasswordResetRequestOutcome.NotFound());
        }

        var resetToken = await users.GeneratePasswordResetTokenAsync(user);
        return ResultExtensions.Success<PasswordResetRequestOutcome>(
            new PasswordResetRequestOutcome.Found(user.Id.ToString(), user.Email!, resetToken));
    }

    public async Task<Result<string>> ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());

        // A disabled account is refused before Identity runs, so its token is not consumed and nothing changes.
        if (user is null || user.IsDisabled)
        {
            return ResultExtensions.Failure<string>(new ValidationError(InvalidResetMessage, "Token"));
        }

        var reset = await users.ResetPasswordAsync(user, token, newPassword);
        if (!reset.Succeeded)
        {
            // A concurrent submission of the same token that committed first changes the concurrency stamp: this attempt lost the race and
            // gets the same outcome as a reused link, not Identity's internal concurrency message.
            return reset.Errors.Any(error => error.Code is _invalidTokenCode or _concurrencyFailureCode)
                ? ResultExtensions.Failure<string>(new ValidationError(InvalidResetMessage, "Token"))
                : ResultExtensions.Failure<string>(IdentityErrors(reset));
        }

        await RevokeSubjectAsync(user.Id.ToString(), cancellationToken);
        return ResultExtensions.Success(user.Email ?? string.Empty);
    }

    public async Task<Result> ChangePasswordAsync(
        string identityProviderSubject,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(identityProviderSubject);
        if (user is null)
        {
            return ResultExtensions.Failure(IncorrectPasswordMessage);
        }

        var changed = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!changed.Succeeded)
        {
            return changed.Errors.Any(error => error.Code == _passwordMismatchCode)
                ? ResultExtensions.Failure(IncorrectPasswordMessage)
                : ResultExtensions.Failure(IdentityErrors(changed));
        }

        await RevokeSubjectAsync(identityProviderSubject, cancellationToken);
        return ResultExtensions.Success();
    }

    public async Task<Result> SignOutAsync(string identityProviderSubject, CancellationToken cancellationToken)
    {
        await RevokeSubjectAsync(identityProviderSubject, cancellationToken);
        return ResultExtensions.Success();
    }

    private async Task<List<IError>> ValidatePasswordAsync(string email, string password)
    {
        var probe = new AuthUser { UserName = email, Email = email };
        var errors = new List<IError>();
        foreach (var validator in users.PasswordValidators)
        {
            var validation = await validator.ValidateAsync(users, probe, password);
            if (!validation.Succeeded)
            {
                errors.AddRange(IdentityErrors(validation));
            }
        }

        return errors;
    }

    private async Task RevokeSubjectAsync(string subject, CancellationToken cancellationToken)
    {
        await foreach (var token in tokens.FindBySubjectAsync(subject, cancellationToken))
        {
            await tokens.TryRevokeAsync(token, cancellationToken);
        }

        await foreach (var authorization in authorizations.FindBySubjectAsync(subject, cancellationToken))
        {
            await authorizations.TryRevokeAsync(authorization, cancellationToken);
        }
    }

    private static List<IError> IdentityErrors(IdentityResult result) =>
        result.Errors.Select(error => (IError)new ValidationError(error.Description, _passwordField)).ToList();
}
