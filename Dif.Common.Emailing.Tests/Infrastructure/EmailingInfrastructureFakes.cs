namespace Dif.Common.Emailing.Tests.Infrastructure;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>Returns one fixed effective configuration: the SMTP tests point it at the loopback fake server.</summary>
public sealed class StaticServerSettingsProvider(EffectiveEmailServer server) : IEmailServerSettingsProvider
{
    public Task<Result<EffectiveEmailServer>> GetAsync(CancellationToken cancellationToken) => Task.FromResult(Result.Ok(server));
}

/// <summary>Fixed development flag for infrastructure tests.</summary>
public sealed class FixedEmailingEnvironment(bool isDevelopment) : IEmailingEnvironment
{
    public bool IsDevelopment { get; } = isDevelopment;
}

public static class EmailingInfrastructureFactory
{
    public const string PublicBaseUrl = "https://app.example.test";

    /// <summary>The effective configuration for the loopback fake server (development, so the loopback host is allowed).</summary>
    public static EffectiveEmailServer LoopbackServer(int port, string? userName = null, string? password = null) =>
        new(
            EmailServerSettings.Create("127.0.0.1", port, SmtpSecurity.None, userName, "no-reply@example.test", PublicBaseUrl, isDevelopment: true).Value,
            password,
            EmailServerSource.Baseline);
}
