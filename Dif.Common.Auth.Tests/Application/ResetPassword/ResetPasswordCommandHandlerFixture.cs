namespace Dif.Common.Auth.Tests.Application.ResetPassword;

using Dif.Common.ResultExtensions;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Application.ResetPassword;
using Dif.Common.Auth.Tests.Support;
using Dif.Common.Auth.TestHost;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

public sealed class ResetPasswordCommandHandlerFixture
{
    public const string InvalidTokenMessage = "The reset link is invalid or has expired.";
    public const string Email = "person@example.test";
    public const string NewPassword = "New-Passw0rd!";
    public static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 30, 0, TimeSpan.Zero);

    public Mock<IAuthAccountService> Identity { get; } = new();
    public CapturingEmailDispatcher Queue { get; } = new();
    public RecordingLogger<ResetPasswordCommandHandler> Logger { get; } = new();
    public FakeClock Clock { get; } = new(Now);
    public int IdentityCalls { get; private set; }

    public ResetPasswordCommandHandlerFixture WithIdentityResult(Result result) =>
        WithIdentityOutcome(result.IsSuccess ? Result.Ok(Email) : Result.Fail<string>(result.Errors));

    /// <summary>Identity reports the registered address of the account it reset.</summary>
    public ResetPasswordCommandHandlerFixture WithStoredAccountEmail(string storedEmail) => WithIdentityOutcome(Result.Ok(storedEmail));

    private ResetPasswordCommandHandlerFixture WithIdentityOutcome(Result<string> outcome)
    {
        Identity
            .Setup(x => x.ResetPasswordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback(() => IdentityCalls++)
            .ReturnsAsync(outcome);
        return this;
    }

    public ResetPasswordCommandHandlerFixture WithQueueThrowing()
    {
        Queue.Accept = _ => throw new InvalidOperationException("queue unavailable");
        return this;
    }

    public ResetPasswordCommandHandler CreateSut() => new(Identity.Object, Queue, Clock, new AuthEmailOptions(), FrenchTexts.Instance, Logger);

    public static ResetPasswordCommand Command(string token = "reset-token", string confirm = NewPassword) =>
        new(Email, token, NewPassword, confirm);

    public static Result InvalidToken() => ResultExtensions.Failure(InvalidTokenMessage);
}
