namespace Dif.Common.Auth.Application;

/// <summary>
/// Internal to the reset-request flow; never surfaced to the HTTP response. <see cref="Found"/> is returned only for an eligible account
/// (confirmed, not disabled) and carries the reset token so the handler can email it. Every other address gets <see cref="NotFound"/>
/// (no email, no visible difference).
/// </summary>
public abstract record PasswordResetRequestOutcome
{
    public sealed record Found(string UserId, string Email, string ResetToken) : PasswordResetRequestOutcome
    {
        public override string ToString() => $"Found {{ UserId = {UserId}, Email = <redacted>, ResetToken = <redacted> }}";
    }

    public sealed record NotFound : PasswordResetRequestOutcome;
}
