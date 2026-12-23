namespace Dif.Common.Emailing.Application.Templates.UpdateEmailTemplate;

using Dif.Common.ResultExtensions;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

/// <summary>
/// Validates the content in the Domain, then persists it through the catalog. A stale or missing version is refused before any write
/// (409 / 428 style), and the catalog re-checks the version under its own lock. Success is reported only after persistence.
/// </summary>
public sealed class UpdateEmailTemplateCommandHandler(
    IEmailTemplateCatalog catalog,
    IEmailingCaller caller,
    ILogger<UpdateEmailTemplateCommandHandler> logger) : ICommandHandler<UpdateEmailTemplateCommand, EmailTemplateResponse>
{
    public async Task<Result<EmailTemplateResponse>> HandleAsync(UpdateEmailTemplateCommand command, CancellationToken cancellationToken)
    {
        var subject = caller.Subject ?? "unknown";
        var snapshot = catalog.Current;
        if (snapshot.IsFailed)
        {
            return EmailingFailures.Fail<EmailTemplateResponse>(snapshot.Errors);
        }

        var current = snapshot.Value.Find(command.Id);
        if (current is null)
        {
            EmailingLog.Operation(logger, "template.update", subject, "not_found");
            return ResultExtensions.Failure<EmailTemplateResponse>(new NotFoundError("The email template was not found.", "EmailTemplate", command.Id));
        }

        if (command.Version is null)
        {
            return ResultExtensions.Failure<EmailTemplateResponse>(new ValidationError("A template version is required.", nameof(command.Version)));
        }

        if (command.Version != current.Version)
        {
            EmailingLog.Operation(logger, "template.update", subject, "version_conflict");
            return ResultExtensions.Failure<EmailTemplateResponse>(new ConflictError("The template changed since it was read. Reload it and try again.", command.Id));
        }

        var updated = current.WithContent(command.Name, command.Subject, command.TextBody, command.HtmlBody, command.RequiredKeys);
        if (updated.IsFailed)
        {
            EmailingLog.Operation(logger, "template.update", subject, "invalid");
            return EmailingFailures.Fail<EmailTemplateResponse>(updated.Errors);
        }

        var saved = await catalog.UpdateAsync(updated.Value, current.Version, cancellationToken);
        if (saved.IsFailed)
        {
            EmailingLog.Operation(logger, "template.update", subject, "persist_failed");
            return EmailingFailures.Fail<EmailTemplateResponse>(saved.Errors);
        }

        EmailingLog.TemplateUpdated(logger, saved.Value.Id, saved.Value.Version, subject);
        return ResultExtensions.Success(EmailingMappings.ToResponse(saved.Value));
    }
}
