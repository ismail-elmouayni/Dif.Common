namespace Dif.Common.Auth.Contracts;

/// <summary>Email confirmation link payload. The token is single-use and time-limited.</summary>
public sealed record ConfirmEmailRequest(string UserId, string Token)
{
    public override string ToString() => "ConfirmEmailRequest { UserId = <redacted>, Token = <redacted> }";
}
