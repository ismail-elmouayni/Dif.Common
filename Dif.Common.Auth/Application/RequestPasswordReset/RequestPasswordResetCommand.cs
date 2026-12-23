namespace Dif.Common.Auth.Application.RequestPasswordReset;

using Dif.Common.UseCaseHandling.Handlers;

/// <summary>Starts a password reset without disclosing whether the email belongs to an account. Anonymous.</summary>
public sealed record RequestPasswordResetCommand(string Email) : ICommand
{
    public string CommandType => nameof(RequestPasswordResetCommand);

    /// <summary>The address is never printed: the logging behavior writes each request with its text.</summary>
    public override string ToString() => "RequestPasswordResetCommand { Email = <redacted> }";
}
