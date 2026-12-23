namespace Dif.Common.Emailing.Infrastructure;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

/// <summary>
/// Log-only <see cref="IEmailSender"/> for environments without an SMTP provider. Templated mail is still rendered, so an invalid catalog
/// fails here as it would for SMTP. It logs identifiers only: never an address, a link, a token or the rendered content.
/// </summary>
public sealed partial class LoggingEmailSender(
    IEmailTemplateCatalog catalog,
    IEmailingEnvironment environment,
    ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task<Result> SendAsync(TemplatedEmail message, CancellationToken cancellationToken)
    {
        var snapshot = catalog.Current;
        if (snapshot.IsFailed)
        {
            return Task.FromResult(Result.Fail(snapshot.Errors));
        }

        var template = snapshot.Value.Find(message.TemplateId);
        if (template is null)
        {
            return Task.FromResult(Result.Fail(EmailingErrors.Problem(EmailingErrors.TemplateNotFound, "The email template was not found.")));
        }

        var rendered = template.Render(message.Context, environment.IsDevelopment);
        if (rendered.IsFailed)
        {
            return Task.FromResult(Result.Fail(rendered.Errors));
        }

        LogPrepared(logger, message.TemplateId);
        return Task.FromResult(Result.Ok());
    }

    public Task<Result> SendAsync(ComposedEmail message, CancellationToken cancellationToken)
    {
        LogComposedPrepared(logger, message.Kind);
        return Task.FromResult(Result.Ok());
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Email {Kind} prepared; no email provider is configured, so nothing was delivered.")]
    private static partial void LogComposedPrepared(ILogger logger, string kind);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Email for template {TemplateId} prepared; no email provider is configured, so nothing was delivered.")]
    private static partial void LogPrepared(ILogger logger, string templateId);
}
