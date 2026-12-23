namespace Dif.Common.Auth.Contracts;

/// <summary>The new password is written once and must match <see cref="ConfirmPassword"/>. Both are never printed.</summary>
public sealed record ResetPasswordRequest(string Email, string Token, string NewPassword, string ConfirmPassword)
{
    public override string ToString() =>
        "ResetPasswordRequest { Email = <redacted>, Token = <redacted>, NewPassword = <redacted>, ConfirmPassword = <redacted> }";
}
