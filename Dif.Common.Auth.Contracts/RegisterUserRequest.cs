namespace Dif.Common.Auth.Contracts;

/// <summary>Registration form payload. The password is never echoed back or logged.</summary>
public sealed record RegisterUserRequest(string Email, string Password, string? DisplayName)
{
    public override string ToString() => "RegisterUserRequest { Email = <redacted>, Password = <redacted>, DisplayName = <redacted> }";
}
