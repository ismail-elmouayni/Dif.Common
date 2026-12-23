namespace Dif.Common.Auth.Tests.Application.SignOut;

using Dif.Common.ResultExtensions;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Application.SignOut;
using FluentResults;

public sealed class SignOutCommandHandlerFixture
{
    public const string Subject = "subject-signing-out";

    public Mock<IAuthCaller> CurrentUser { get; } = new();
    public Mock<IAuthAccountService> Identity { get; } = new();

    public SignOutCommandHandlerFixture()
    {
        CurrentUser.SetupGet(x => x.IsAuthenticated).Returns(true);
        CurrentUser.SetupGet(x => x.Subject).Returns(Subject);
        Identity
            .Setup(x => x.SignOutAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ResultExtensions.Success());
    }

    public SignOutCommandHandler CreateSut() => new(CurrentUser.Object, Identity.Object);
}
