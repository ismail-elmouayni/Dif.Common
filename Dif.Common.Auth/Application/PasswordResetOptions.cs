namespace Dif.Common.Auth.Application;

/// <summary><c>Authentication:PasswordReset</c>. The token lifetime applies only to reset tokens; confirmation tokens keep theirs.</summary>
public sealed class PasswordResetOptions
{
    public const int MinimumLifetimeMinutes = 5;
    public const int MaximumLifetimeMinutes = 1440;

    public int TokenLifetimeMinutes { get; set; } = 60;

    public int RequestsPerAddressPerHour { get; set; } = 3;

    public TimeSpan TokenLifetime => TimeSpan.FromMinutes(TokenLifetimeMinutes);
}
