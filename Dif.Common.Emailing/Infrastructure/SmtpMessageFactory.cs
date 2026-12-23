namespace Dif.Common.Emailing.Infrastructure;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using FluentResults;
using MailKit.Security;
using MimeKit;

/// <summary>
/// Builds the outgoing message. A rendered template is a multipart/alternative with the text and HTML parts, the sender display name
/// and a correlation header; a composed message has the parts and the sender name the host gave.
/// Header values are checked first, so a line break can never start a new header.
/// </summary>
internal static class SmtpMessageFactory
{
    public const string CorrelationHeader = "X-Correlation-Id";

    public static Result<MimeMessage> Create(
        EffectiveEmailServer server,
        string to,
        RenderedEmail rendered,
        string? correlationId,
        string senderName)
    {
        if (correlationId is not null && !IsSafeToken(correlationId))
        {
            return Result.Fail<MimeMessage>(EmailingErrors.Problem(EmailingErrors.ContentRequired, "The correlation identifier is not valid.", "CorrelationId"));
        }

        var recipient = ValidateEnvelope(to, rendered.Subject);
        if (recipient.IsFailed)
        {
            return Result.Fail<MimeMessage>(recipient.Errors);
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(senderName, server.Settings.FromAddress));
        message.To.Add(recipient.Value);
        message.Subject = rendered.Subject;
        if (correlationId is not null)
        {
            message.Headers.Replace(CorrelationHeader, correlationId);
        }

        var body = new BodyBuilder { TextBody = rendered.TextBody, HtmlBody = rendered.HtmlBody };
        message.Body = body.ToMessageBody();
        return Result.Ok(message);
    }

    /// <summary>A message the host wrote: plain text without an HTML body, and no sender name unless one is given.</summary>
    public static Result<MimeMessage> Create(EffectiveEmailServer server, ComposedEmail email)
    {
        var recipient = ValidateEnvelope(email.To, email.Subject);
        if (recipient.IsFailed)
        {
            return Result.Fail<MimeMessage>(recipient.Errors);
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(email.SenderName, server.Settings.FromAddress));
        message.To.Add(recipient.Value);
        message.Subject = email.Subject;
        message.Body = email.HtmlBody is null
            ? new TextPart("plain") { Text = email.TextBody }
            : new BodyBuilder { TextBody = email.TextBody, HtmlBody = email.HtmlBody }.ToMessageBody();
        return Result.Ok(message);
    }

    private static Result<MailboxAddress> ValidateEnvelope(string to, string subject)
    {
        if (subject.Contains('\r') || subject.Contains('\n'))
        {
            return Result.Fail<MailboxAddress>(EmailingErrors.Problem(EmailingErrors.SubjectNewline, "The rendered subject must not contain a line break."));
        }

        return MailboxAddress.TryParse(to, out var recipient)
            ? Result.Ok(recipient)
            : Result.Fail<MailboxAddress>(EmailingErrors.Problem(EmailingErrors.RecipientNotAllowed, "The recipient address is not valid.", "To"));
    }

    public static SecureSocketOptions ToSocketOptions(SmtpSecurity security) => security switch
    {
        SmtpSecurity.None => SecureSocketOptions.None,
        SmtpSecurity.Auto => SecureSocketOptions.Auto,
        SmtpSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
        SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
        SmtpSecurity.StartTlsWhenAvailable => SecureSocketOptions.StartTlsWhenAvailable,
        _ => throw new ArgumentOutOfRangeException(nameof(security), security, "Unsupported transport security."),
    };

    private static bool IsSafeToken(string value) =>
        value.Length is > 0 and <= 64 && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
}
