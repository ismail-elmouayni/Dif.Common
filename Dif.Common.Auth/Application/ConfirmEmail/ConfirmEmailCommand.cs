namespace Dif.Common.Auth.Application.ConfirmEmail;

using Dif.Common.UseCaseHandling.Handlers;

/// <summary>Confirms an email address with the single-use token from the confirmation email. Anonymous.</summary>
public sealed record ConfirmEmailCommand(string UserId, string Token) : ICommand
{
    public string CommandType => nameof(ConfirmEmailCommand);

    /// <summary>The token and the account id are never printed.</summary>
    public override string ToString() => "ConfirmEmailCommand { UserId = <redacted>, Token = <redacted> }";
}
