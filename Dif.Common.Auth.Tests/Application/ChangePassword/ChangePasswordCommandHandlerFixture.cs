namespace Dif.Common.Auth.Tests.Application.ChangePassword;

using Dif.Common.ResultExtensions;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Application.ChangePassword;
using FluentResults;

public sealed class ChangePasswordCommandHandlerFixture
{
    public const string Subject = "subject-owner";

    public Mock<IAuthCaller> CurrentUser { get; } = new();
    public Mock<IAuthAccountService> Identity { get; } = new();

    public ChangePasswordCommandHandlerFixture AsAuthenticated()
    {
        CurrentUser.SetupGet(x => x.IsAuthenticated).Returns(true);
        CurrentUser.SetupGet(x => x.Subject).Returns(Subject);
        return this;
    }

    public ChangePasswordCommandHandlerFixture AsAnonymous()
    {
        CurrentUser.SetupGet(x => x.IsAuthenticated).Returns(false);
        CurrentUser.SetupGet(x => x.Subject).Returns((string?)null);
        return this;
    }

    public ChangePasswordCommandHandlerFixture WithIdentityResult(Result result)
    {
        Identity
            .Setup(x => x.ChangePasswordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
        return this;
    }

    public ChangePasswordCommandHandler CreateSut() => new(CurrentUser.Object, Identity.Object);

    public static ChangePasswordCommand Command(string currentPassword = "Current-Passw0rd!") =>
        new(currentPassword, "New-Passw0rd!");

    public static Result WrongCurrentPassword() => ResultExtensions.Failure("The current password is incorrect.");
}
