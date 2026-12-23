namespace Dif.Common.Auth.Application.ChangePassword;

using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline.Behaviors.Authentication;

/// <summary>Changes the caller's password after confirming the current one. Caller is taken from the context.</summary>
public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : ICommand, IRequireAuthentication
{
    public string CommandType => nameof(ChangePasswordCommand);

    /// <summary>Both passwords are never printed: the logging behavior writes each request with its text.</summary>
    public override string ToString() => "ChangePasswordCommand { CurrentPassword = <redacted>, NewPassword = <redacted> }";
}
