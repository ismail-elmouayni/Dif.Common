namespace Dif.Common.Emailing.Infrastructure;

using System.Net.Sockets;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Domain;
using FluentResults;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;

/// <summary>
/// MailKit delivery over the effective SMTP configuration (override or baseline). Templated mail is rendered from the catalog snapshot
/// of this send and sent as multipart/alternative; a composed message is sent as the host wrote it. Each send is bounded to 15 seconds. Neither
/// addresses, tokens, links nor content are logged: only the template id (or the kind of a composed message) and a sanitized reason.
/// </summary>
public sealed partial class SmtpEmailSender(
    IEmailServerSettingsProvider settings,
    IEmailTemplateCatalog catalog,
    IEmailingEnvironment environment,
    EmailingOptions options,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(15);

    public async Task<Result> SendAsync(TemplatedEmail message, CancellationToken cancellationToken)
    {
        var snapshot = catalog.Current;
        if (snapshot.IsFailed)
        {
            return Result.Fail(snapshot.Errors);
        }

        var template = snapshot.Value.Find(message.TemplateId);
        if (template is null)
        {
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.TemplateNotFound, "The email template was not found."));
        }

        var rendered = template.Render(message.Context, environment.IsDevelopment);
        if (rendered.IsFailed)
        {
            return Result.Fail(rendered.Errors);
        }

        var effective = await settings.GetAsync(cancellationToken);
        if (effective.IsFailed)
        {
            return Result.Fail(effective.Errors);
        }

        var mail = SmtpMessageFactory.Create(effective.Value, message.To, rendered.Value, message.CorrelationId, options.ProductName);
        if (mail.IsFailed)
        {
            return Result.Fail(mail.Errors);
        }

        return await DeliverAsync(effective.Value, mail.Value, message.TemplateId, cancellationToken);
    }

    public async Task<Result> SendAsync(ComposedEmail message, CancellationToken cancellationToken)
    {
        var effective = await settings.GetAsync(cancellationToken);
        if (effective.IsFailed)
        {
            return Result.Fail(effective.Errors);
        }

        var mail = SmtpMessageFactory.Create(effective.Value, message);
        return mail.IsFailed
            ? Result.Fail(mail.Errors)
            : await DeliverAsync(effective.Value, mail.Value, message.Kind, cancellationToken);
    }

    private async Task<Result> DeliverAsync(EffectiveEmailServer server, MimeMessage mail, string templateId, CancellationToken cancellationToken)
    {
        if (server.Settings.UserName is not null && !server.HasPassword)
        {
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.ServerNotConfigured, "SMTP authentication is configured without a password."));
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SendTimeout);
        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(server.Settings.Host, server.Settings.Port, SmtpMessageFactory.ToSocketOptions(server.Settings.Security), timeout.Token);
            if (server.Settings.UserName is not null)
            {
                await client.AuthenticateAsync(server.Settings.UserName, server.Password ?? string.Empty, timeout.Token);
            }

            await client.SendAsync(mail, timeout.Token);
            await client.DisconnectAsync(quit: true, timeout.Token);
            LogSent(logger, templateId);
            return Result.Ok();
        }
        catch (Exception exception) when (IsDeliveryFailure(exception, cancellationToken))
        {
            LogFailed(logger, templateId, exception.GetType().Name);
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.SmtpFailed, "The SMTP server did not accept the message."));
        }
    }

    private static bool IsDeliveryFailure(Exception exception, CancellationToken cancellationToken) => exception switch
    {
        OperationCanceledException => !cancellationToken.IsCancellationRequested,
        ProtocolException or SmtpCommandException or AuthenticationException or SslHandshakeException or IOException or SocketException => true,
        _ => false,
    };

    [LoggerMessage(EventId = 2401, Level = LogLevel.Information, Message = "Email for template {TemplateId} accepted by the SMTP server.")]
    private static partial void LogSent(ILogger logger, string templateId);

    [LoggerMessage(EventId = 2402, Level = LogLevel.Warning, Message = "Email for template {TemplateId} was not accepted ({Reason}).")]
    private static partial void LogFailed(ILogger logger, string templateId, string reason);
}
