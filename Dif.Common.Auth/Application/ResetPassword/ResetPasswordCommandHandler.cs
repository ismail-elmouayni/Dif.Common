namespace Dif.Common.Auth.Application.ResetPassword;

using Dif.Common.Auth.Contracts.Texts;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

/// <summary>
/// Checks the confirmation before Identity is called, so a mismatch never consumes the token. After a successful reset the
/// account holder is notified; a failed notification is logged and the reset stays successful.
/// </summary>
public sealed partial class ResetPasswordCommandHandler(
    IAuthAccountService identity,
    IEmailDispatcher dispatchQueue,
    TimeProvider clock,
    AuthEmailOptions emails,
    IAuthTexts texts,
    ILogger<ResetPasswordCommandHandler> logger) : ICommandHandler<ResetPasswordCommand>
{
    public async Task<Result> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        if (!string.Equals(command.NewPassword, command.ConfirmPassword, StringComparison.Ordinal))
        {
            RecoveryLog.ResetOutcome(logger, "confirmation_mismatch");
            return Result.Fail(new ValidationError(texts[AuthTextKeys.ResetMismatch], nameof(command.ConfirmPassword)));
        }

        var reset = await identity.ResetPasswordAsync(command.Email, command.Token, command.NewPassword, cancellationToken);
        if (reset.IsFailed)
        {
            RecoveryLog.ResetOutcome(logger, "rejected");
            return Result.Fail(reset.Errors);
        }

        RecoveryLog.ResetOutcome(logger, "succeeded");
        QueuePasswordChangedNotification(reset.Value);
        return Result.Ok();
    }

    /// <summary>The notice goes to the registered address returned by Identity, never to the address the caller typed.</summary>
    private void QueuePasswordChangedNotification(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            RecoveryLog.NotificationFailed(logger, "no_address");
            return;
        }

        try
        {
            var context = AuthEmailContexts.PasswordChanged(clock.GetUtcNow());
            if (context.IsFailed)
            {
                RecoveryLog.NotificationFailed(logger, "context_invalid");
                return;
            }

            if (!dispatchQueue.TryEnqueue(new TemplatedEmail(email.Trim(), emails.PasswordChangedTemplateId, context.Value)))
            {
                RecoveryLog.NotificationFailed(logger, "queue_rejected");
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            RecoveryLog.NotificationFailed(logger, exception.GetType().Name);
        }
    }
}
