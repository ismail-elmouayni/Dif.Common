namespace Dif.Common.Auth.Application.ResetPassword;

using Dif.Common.UseCaseHandling.Handlers;

/// <summary>Sets a new password with the single-use reset token. Anonymous.</summary>
public sealed record ResetPasswordCommand(string Email, string Token, string NewPassword, string ConfirmPassword) : ICommand
{
    public string CommandType => nameof(ResetPasswordCommand);

    /// <summary>Address, token and both passwords are never printed.</summary>
    public override string ToString() =>
        "ResetPasswordCommand { Email = <redacted>, Token = <redacted>, NewPassword = <redacted>, ConfirmPassword = <redacted> }";
}
