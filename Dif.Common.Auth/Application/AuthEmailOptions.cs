namespace Dif.Common.Auth.Application;

/// <summary>The templates of the account messages and the pages of the web application their links open.</summary>
public sealed class AuthEmailOptions
{
    /// <summary>Keys supplied: <c>recovery_url</c>, <c>validity_duration</c>.</summary>
    public string PasswordResetTemplateId { get; set; } = "password-reset";

    /// <summary>Keys supplied: <c>confirmation_url</c>, and <c>logo_url</c> when <see cref="LogoPath"/> is set.</summary>
    public string AccountCreationTemplateId { get; set; } = "account-creation";

    /// <summary>Key supplied: <c>changed_at</c>.</summary>
    public string PasswordChangedTemplateId { get; set; } = "password-changed";

    /// <summary>The page that asks for a reset, linked from the sign-in page.</summary>
    public string PasswordResetPath { get; set; } = "/password-reset";

    /// <summary>The page that reads the address and the token of a reset link.</summary>
    public string PasswordResetConfirmPath { get; set; } = "/password-reset/confirm";

    /// <summary>The page that reads the account and the token of a confirmation link.</summary>
    public string ConfirmEmailPath { get; set; } = "/confirm-email";

    /// <summary>The registration page, linked from the sign-in page.</summary>
    public string RegisterPath { get; set; } = "/register";

    /// <summary>The logo of the confirmation message, below the public address of the web application. Null sends no logo.</summary>
    public string? LogoPath { get; set; }
}
