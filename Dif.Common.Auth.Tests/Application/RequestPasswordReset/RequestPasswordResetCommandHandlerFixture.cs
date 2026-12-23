namespace Dif.Common.Auth.Tests.Application.RequestPasswordReset;

using Dif.Common.Emailing.Application;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Application.RequestPasswordReset;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Auth.Tests.Support;
using Dif.Common.Auth.TestHost;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

public sealed class RequestPasswordResetCommandHandlerFixture
{
    public const string Email = "known.person@example.test";
    public const string UserId = "3f2b1c9e-0000-4000-8000-000000000001";
    public const string ResetToken = "x/y+z=reset";
    public const string BaseUrl = "https://app.example.test";

    public Mock<IAuthAccountService> Identity { get; } = new();
    public Mock<IRecoveryThrottle> Throttle { get; } = new();
    public Mock<IEmailServerSettingsProvider> ServerSettings { get; } = new();
    public CapturingEmailDispatcher Queue { get; } = new();
    public RecordingLogger<RequestPasswordResetCommandHandler> Logger { get; } = new();
    public PasswordResetOptions Options { get; } = new();
    public List<string> ThrottleKeys { get; } = [];

    public RequestPasswordResetCommandHandlerFixture()
    {
        Throttle
            .Setup(x => x.TryAcquire(It.IsAny<string>()))
            .Callback<string>(ThrottleKeys.Add)
            .Returns(true);
        ServerSettings
            .Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => Result.Ok(Effective()));
    }

    public RequestPasswordResetCommandHandlerFixture WithFoundAccount()
    {
        Identity
            .Setup(x => x.RequestPasswordResetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<PasswordResetRequestOutcome>(new PasswordResetRequestOutcome.Found(UserId, Email, ResetToken)));
        return this;
    }

    public RequestPasswordResetCommandHandlerFixture WithUnknownEmail()
    {
        Identity
            .Setup(x => x.RequestPasswordResetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<PasswordResetRequestOutcome>(new PasswordResetRequestOutcome.NotFound()));
        return this;
    }

    public RequestPasswordResetCommandHandlerFixture WithThrottle(bool allowed)
    {
        Throttle.Setup(x => x.TryAcquire(It.IsAny<string>())).Returns(allowed);
        return this;
    }

    public RequestPasswordResetCommandHandlerFixture WithSettingsUnavailable()
    {
        ServerSettings
            .Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Fail<EffectiveEmailServer>("catalog_unavailable"));
        return this;
    }

    public RequestPasswordResetCommandHandlerFixture WithQueueRejecting()
    {
        Queue.Accept = _ => false;
        return this;
    }

    public RequestPasswordResetCommandHandler CreateSut() =>
        new(Identity.Object, Throttle.Object, ServerSettings.Object, Queue, Options, new AuthEmailOptions(), FrenchTexts.Instance, Logger);

    public static EffectiveEmailServer Effective() =>
        new(
            EmailServerSettings.Create("smtp.example.test", 587, SmtpSecurity.StartTls, null, "no-reply@example.test", BaseUrl, isDevelopment: false).Value,
            Password: null,
            Source: EmailServerSource.Baseline);
}
