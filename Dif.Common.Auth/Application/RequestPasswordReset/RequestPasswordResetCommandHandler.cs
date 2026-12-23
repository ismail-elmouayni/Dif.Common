namespace Dif.Common.Auth.Application.RequestPasswordReset;

using Dif.Common.ResultExtensions;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Auth.Contracts;
using Dif.Common.Auth.Contracts.Texts;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

/// <summary>
/// Every outcome returns the same acknowledgement. The recovery email is only queued for an eligible account that is not throttled;
/// a failure to build or queue it is logged and swallowed, so it never changes the response.
/// </summary>
public sealed partial class RequestPasswordResetCommandHandler(
    IAuthAccountService identity,
    IRecoveryThrottle throttle,
    IEmailServerSettingsProvider serverSettings,
    IEmailDispatcher dispatchQueue,
    PasswordResetOptions options,
    AuthEmailOptions emails,
    IAuthTexts texts,
    ILogger<RequestPasswordResetCommandHandler> logger)
    : ICommandHandler<RequestPasswordResetCommand, RequestPasswordResetResponse>
{
    public async Task<Result<RequestPasswordResetResponse>> HandleAsync(
        RequestPasswordResetCommand command,
        CancellationToken cancellationToken)
    {
        var normalized = EmailAddress.Normalize(command.Email);
        if (normalized.IsFailed)
        {
            RecoveryLog.Outcome(logger, "invalid_address", "none");
            return Acknowledge();
        }

        // Every path does the same work (throttle, account lookup, settings read), so the response time does not reveal the account
        // state or the throttle. Only an eligible, unthrottled account gets the queued message.
        var allowed = throttle.TryAcquire(normalized.Value);
        var outcome = await identity.RequestPasswordResetAsync(normalized.Value, cancellationToken);
        var server = await ReadServerAsync(cancellationToken);
        if (outcome.IsFailed)
        {
            return ResultExtensions.Failure<RequestPasswordResetResponse>(outcome.Errors);
        }

        if (outcome.Value is not PasswordResetRequestOutcome.Found found)
        {
            RecoveryLog.Outcome(logger, "not_eligible", "none");
            return Acknowledge();
        }

        if (!allowed)
        {
            RecoveryLog.Outcome(logger, "throttled", found.UserId);
            return Acknowledge();
        }

        QueueResetEmail(found, server);
        return Acknowledge();
    }

    private async Task<Result<EffectiveEmailServer>> ReadServerAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await serverSettings.GetAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Result.Fail<EffectiveEmailServer>(exception.GetType().Name);
        }
    }

    private Result<RequestPasswordResetResponse> Acknowledge() =>
        ResultExtensions.Success(new RequestPasswordResetResponse(texts[AuthTextKeys.ResetAcknowledgement]));

    private void QueueResetEmail(PasswordResetRequestOutcome.Found found, Result<EffectiveEmailServer> server)
    {
        try
        {
            if (server.IsFailed)
            {
                RecoveryLog.DeliveryFailed(logger, "settings_unavailable", found.UserId);
                return;
            }

            var context = AuthEmailContexts.PasswordReset(emails, server.Value.Settings.PublicBaseUrl, found.Email, found.ResetToken, options.TokenLifetime);
            if (context.IsFailed)
            {
                RecoveryLog.DeliveryFailed(logger, "context_invalid", found.UserId);
                return;
            }

            if (!dispatchQueue.TryEnqueue(new TemplatedEmail(found.Email, emails.PasswordResetTemplateId, context.Value)))
            {
                RecoveryLog.DeliveryFailed(logger, "queue_rejected", found.UserId);
                return;
            }

            RecoveryLog.Outcome(logger, "requested", found.UserId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            RecoveryLog.DeliveryFailed(logger, exception.GetType().Name, found.UserId);
        }
    }
}
