namespace Dif.Common.Auth.Application.RegisterUser;

using Dif.Common.ResultExtensions;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Auth.Contracts;
using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>
/// The response is identical for a new and an already-registered email. Only a new account
/// gets a confirmation email; an already-registered address is not notified. The confirmation is sent
/// inline from the account-creation template.
/// </summary>
public sealed class RegisterUserCommandHandler(
    IAuthAccountService identity,
    IEmailSender emailSender,
    IEmailServerSettingsProvider serverSettings,
    AuthEmailOptions emails)
    : ICommandHandler<RegisterUserCommand, RegisterUserResponse>
{
    public const string AcknowledgementMessage = "If the address can be registered, a confirmation email has been sent.";

    public async Task<Result<RegisterUserResponse>> HandleAsync(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        var outcome = await identity.RegisterAsync(command.Email, command.Password, command.DisplayName, cancellationToken);
        if (outcome.IsFailed)
        {
            return ResultExtensions.Failure<RegisterUserResponse>(outcome.Errors);
        }

        if (outcome.Value is IdentityRegistrationOutcome.Created created)
        {
            var server = await serverSettings.GetAsync(cancellationToken);
            if (server.IsFailed)
            {
                return ResultExtensions.Failure<RegisterUserResponse>(server.Errors);
            }

            var context = AuthEmailContexts.AccountCreation(emails, server.Value.Settings.PublicBaseUrl, created.UserId, created.ConfirmationToken);
            if (context.IsFailed)
            {
                return ResultExtensions.Failure<RegisterUserResponse>(context.Errors);
            }

            var sent = await emailSender.SendAsync(
                new TemplatedEmail(command.Email, emails.AccountCreationTemplateId, context.Value),
                cancellationToken);
            if (sent.IsFailed)
            {
                return ResultExtensions.Failure<RegisterUserResponse>(sent.Errors);
            }
        }

        return ResultExtensions.Success(new RegisterUserResponse(AcknowledgementMessage));
    }
}
