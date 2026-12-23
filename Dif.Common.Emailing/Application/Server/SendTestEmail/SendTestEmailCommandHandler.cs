namespace Dif.Common.Emailing.Application.Server.SendTestEmail;

using Dif.Common.ResultExtensions;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

/// <summary>
/// Sends one message to the calling operator (or an approved domain) with a synthetic context: links point to example.invalid and no real
/// token is used, so no account state changes. The reply reports SMTP submission only, not mailbox delivery.
/// </summary>
public sealed class SendTestEmailCommandHandler(
    IEmailServerSettingsProvider provider,
    IEmailServerPolicy policy,
    IEmailTemplateCatalog catalog,
    IEmailSender emailSender,
    IEmailingCaller caller,
    EmailingOptions options,
    IServiceProvider services,
    ILogger<SendTestEmailCommandHandler> logger) : ICommandHandler<SendTestEmailCommand, SendTestEmailResponse>
{
    public const string SubmissionMessage = "SMTP submission accepted. This does not confirm delivery to a mailbox.";
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(15);

    public async Task<Result<SendTestEmailResponse>> HandleAsync(SendTestEmailCommand command, CancellationToken cancellationToken)
    {
        var subject = caller.Subject ?? "unknown";
        var recipient = policy.ValidateRecipient(command.To, caller.Email);
        if (recipient.IsFailed)
        {
            EmailingLog.Operation(logger, "server.test", subject, "recipient_not_allowed");
            return EmailingFailures.Fail<SendTestEmailResponse>(recipient.Errors);
        }

        var effective = await provider.GetAsync(cancellationToken);
        if (effective.IsFailed)
        {
            return EmailingFailures.Fail<SendTestEmailResponse>(effective.Errors);
        }

        var host = await policy.ValidateHostAsync(effective.Value.Settings.Host, cancellationToken);
        if (host.IsFailed)
        {
            return EmailingFailures.Fail<SendTestEmailResponse>(host.Errors);
        }

        var templateId = command.TemplateId ?? options.TestEmail?.TemplateId ?? options.Templates.FirstOrDefault()?.Id ?? string.Empty;
        var snapshot = catalog.Current;
        if (snapshot.IsFailed)
        {
            return EmailingFailures.Fail<SendTestEmailResponse>(snapshot.Errors);
        }

        var template = snapshot.Value.Find(templateId);
        if (template is null)
        {
            return ResultExtensions.Failure<SendTestEmailResponse>(new NotFoundError("The email template was not found.", "EmailTemplate", templateId));
        }

        var context = SyntheticContext(template);
        if (context.IsFailed)
        {
            return EmailingFailures.Fail<SendTestEmailResponse>(context.Errors);
        }

        var correlationId = Guid.NewGuid().ToString("N");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SendTimeout);
        var sent = await emailSender.SendAsync(new TemplatedEmail(recipient.Value, templateId, context.Value, correlationId), timeout.Token);
        if (sent.IsFailed)
        {
            EmailingLog.Operation(logger, "server.test", subject, "send_failed");
            return EmailingFailures.Fail<SendTestEmailResponse>(sent.Errors);
        }

        EmailingLog.Operation(logger, "server.test", subject, "submitted");
        return ResultExtensions.Success(new SendTestEmailResponse(correlationId, SubmissionMessage));
    }

    private Result<EmailTemplateExecutionContext> SyntheticContext(EmailTemplate template)
    {
        var supplied = options.TestEmail?.Values(services);
        var links = options.Templates.Find(template.Id)?.LinkKeys ?? [];
        var values = template.RequiredKeys.ToDictionary(
            key => key,
            key => supplied?.GetValueOrDefault(key)
                ?? (key.EndsWith("_url", StringComparison.Ordinal) || links.Contains(key, StringComparer.Ordinal)
                    ? "https://example.invalid/test/" + key
                    : "test"),
            StringComparer.Ordinal);
        return EmailTemplateExecutionContext.Create(values);
    }
}
