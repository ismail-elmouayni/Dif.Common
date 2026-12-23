namespace Dif.Common.Auth.Application.RegisterUser;

using Dif.Common.UseCaseHandling.Handlers;

/// <summary>Creates an unconfirmed account and sends the confirmation email. Anonymous by design.</summary>
public sealed record RegisterUserCommand(string Email, string Password, string? DisplayName) : ICommand
{
    public string CommandType => nameof(RegisterUserCommand);

    /// <summary>Address, password and display name are never printed.</summary>
    public override string ToString() =>
        "RegisterUserCommand { Email = <redacted>, Password = <redacted>, DisplayName = <redacted> }";
}
