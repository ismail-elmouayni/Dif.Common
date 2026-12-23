namespace Dif.Common.Auth.Tests.Application.ConfirmEmail;

using Dif.Common.ResultExtensions;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Application.ConfirmEmail;
using FluentResults;

public sealed class ConfirmEmailCommandHandlerFixture
{
    public const string InvalidLinkMessage = "The confirmation link is invalid or has expired.";

    public Mock<IAuthAccountService> Identity { get; } = new();

    public ConfirmEmailCommandHandlerFixture WithIdentityResult(Result result)
    {
        Identity
            .Setup(x => x.ConfirmEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
        return this;
    }

    public ConfirmEmailCommandHandler CreateSut() => new(Identity.Object);

    public static ConfirmEmailCommand Command(string token = "token-value") => new("user-id", token);

    public static Result InvalidLink() => ResultExtensions.Failure(InvalidLinkMessage);
}
