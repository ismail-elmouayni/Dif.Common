namespace Dif.Common.Emailing.Application;

using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>
/// Protects the stored SMTP password. The host implements it over its own encryption; the purpose must be bound to the protected value, so
/// that it cannot be read as another secret. Failures are results, and neither they nor any exception may contain the secret.
/// </summary>
public interface IEmailSecretProtector
{
    Result<string> Protect(string plaintext, string purpose);

    /// <summary>Fails when the value is damaged, protected for another purpose or protected with a key that is no longer available.</summary>
    Result<string> Unprotect(string protectedValue, string purpose);
}

/// <summary>Purposes of the secrets the package protects. Changing one makes the stored values unreadable.</summary>
public static class EmailSecretPurposes
{
    public const string SmtpPassword = "emailing.smtp.password";
}

/// <summary>The default when the host registers no protector: a password is refused rather than stored unprotected.</summary>
internal sealed class UnavailableEmailSecretProtector : IEmailSecretProtector
{
    public Result<string> Protect(string plaintext, string purpose) => Result.Fail<string>(EmailingErrors.Problem(
        EmailingErrors.PasswordProtectionUnavailable,
        "The SMTP password cannot be stored: the host registers no secret protection."));

    public Result<string> Unprotect(string protectedValue, string purpose) =>
        Result.Fail<string>(EmailingErrors.Problem(EmailingErrors.PasswordUnreadable, "The stored SMTP password cannot be read; re-enter it."));
}
