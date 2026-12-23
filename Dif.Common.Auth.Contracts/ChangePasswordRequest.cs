namespace Dif.Common.Auth.Contracts;

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword)
{
    public override string ToString() => "ChangePasswordRequest { CurrentPassword = <redacted>, NewPassword = <redacted> }";
}
