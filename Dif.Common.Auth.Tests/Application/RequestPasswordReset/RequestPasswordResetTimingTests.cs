namespace Dif.Common.Auth.Tests.Application.RequestPasswordReset;

using System.Diagnostics;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Application.RequestPasswordReset;
using Dif.Common.Auth.Infrastructure;
using Dif.Common.Auth.Tests.Support;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Infrastructure.Dispatch;
using FluentResults;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>The answer to a reset request gives no hint about the existence of the account, not even by its duration.</summary>
public class RequestPasswordResetTimingTests
{
    [Fact]
    public async Task ResetRequest_WhenAccountIsKnownOrUnknown_ShouldTakeTheSameTimeClassAndAcknowledgeIdentically()
    {
        // Arrange: the settings read is slow, so any path that skips it would be visibly faster.
        var settings = new Mock<IEmailServerSettingsProvider>();
        settings.Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await Task.Delay(300);
                return Result.Ok(RequestPasswordResetCommandHandlerFixture.Effective());
            });
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var throttle = new RecoveryThrottle(cache, new PasswordResetOptions());
        var channel = new EmailDispatchChannel(NullLogger<EmailDispatchChannel>.Instance);
        var knownSut = CreateSut(new PasswordResetRequestOutcome.Found("u-1", "known@example.test", "token"));
        var unknownSut = CreateSut(new PasswordResetRequestOutcome.NotFound());

        // Act
        var knownClock = Stopwatch.StartNew();
        var knownResult = await knownSut.HandleAsync(new RequestPasswordResetCommand("known@example.test"), CancellationToken.None);
        knownClock.Stop();
        var unknownClock = Stopwatch.StartNew();
        var unknownResult = await unknownSut.HandleAsync(new RequestPasswordResetCommand("unknown@example.test"), CancellationToken.None);
        unknownClock.Stop();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(knownResult.Value, unknownResult.Value),
            () => Assert.True(knownClock.Elapsed >= TimeSpan.FromMilliseconds(250)),
            () => Assert.True(unknownClock.Elapsed >= TimeSpan.FromMilliseconds(250)),
            () => Assert.True(Math.Abs((knownClock.Elapsed - unknownClock.Elapsed).TotalMilliseconds) < 200),
            () => Assert.Equal(1, channel.Reader.Count));

        RequestPasswordResetCommandHandler CreateSut(PasswordResetRequestOutcome outcome)
        {
            var identity = new Mock<IAuthAccountService>();
            identity.Setup(x => x.RequestPasswordResetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Ok(outcome));
            return new RequestPasswordResetCommandHandler(
                identity.Object, throttle, settings.Object, channel, new PasswordResetOptions(), new AuthEmailOptions(), FrenchTexts.Instance, NullLogger<RequestPasswordResetCommandHandler>.Instance);
        }
    }
}
