namespace Dif.Common.Auth.Tests.Application.RegisterUser;

using Dif.Common.Emailing.Application;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Tests.Application.RequestPasswordReset;
using Dif.Common.Auth.Application.RegisterUser;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Auth.TestHost;
using Dif.Common.Emailing.Domain;
using FluentResults;

public sealed class RegisterUserCommandHandlerFixture
{
    public const string Email = "new.person@example.test";
    public const string UserId = "3f2c1d8e-0000-4000-8000-000000000001";
    public const string ConfirmationToken = "confirm-token-value";

    public Mock<IAuthAccountService> Identity { get; } = new();
    public Mock<IEmailSender> EmailSender { get; } = new();
    public Mock<IEmailServerSettingsProvider> ServerSettings { get; } = new();
    public List<TemplatedEmail> SentConfirmations { get; } = [];

    public RegisterUserCommandHandlerFixture()
    {
        EmailSender
            .Setup(x => x.SendAsync(It.IsAny<TemplatedEmail>(), It.IsAny<CancellationToken>()))
            .Callback<TemplatedEmail, CancellationToken>((message, _) => SentConfirmations.Add(message))
            .ReturnsAsync(Result.Ok());
        ServerSettings
            .Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(RequestPasswordResetCommandHandlerFixtureEffective()));
    }

    public RegisterUserCommandHandlerFixture WithNewAccount()
    {
        Identity
            .Setup(x => x.RegisterAsync(Email, It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FluentResults.Result.Ok<IdentityRegistrationOutcome>(
                new IdentityRegistrationOutcome.Created(UserId, ConfirmationToken)));
        return this;
    }

    public RegisterUserCommandHandlerFixture WithAlreadyRegisteredAccount()
    {
        Identity
            .Setup(x => x.RegisterAsync(Email, It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FluentResults.Result.Ok<IdentityRegistrationOutcome>(new IdentityRegistrationOutcome.AlreadyRegistered()));
        return this;
    }

    public RegisterUserCommandHandler CreateSut() => new(Identity.Object, EmailSender.Object, ServerSettings.Object, new AuthEmailOptions { LogoPath = "/images/logo.svg" });

    public static RegisterUserCommand Command() => new(Email, "Correct-Horse-42!", "New Person");

    private static EffectiveEmailServer RequestPasswordResetCommandHandlerFixtureEffective() =>
        RequestPasswordResetCommandHandlerFixture.Effective();
}
