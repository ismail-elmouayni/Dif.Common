namespace Dif.Common.Auth.Contracts;

public sealed record RequestPasswordResetRequest(string Email)
{
    public override string ToString() => "RequestPasswordResetRequest { Email = <redacted> }";
}
