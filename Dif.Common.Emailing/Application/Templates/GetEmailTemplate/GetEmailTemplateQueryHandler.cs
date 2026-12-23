namespace Dif.Common.Emailing.Application.Templates.GetEmailTemplate;

using Dif.Common.ResultExtensions;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;
using FluentResults;

public sealed class GetEmailTemplateQueryHandler(IEmailTemplateCatalog catalog) : IQueryHandler<GetEmailTemplateQuery, EmailTemplateResponse>
{
    public Task<Result<EmailTemplateResponse>> HandleAsync(GetEmailTemplateQuery query, CancellationToken cancellationToken)
    {
        var snapshot = catalog.Current;
        if (snapshot.IsFailed)
        {
            return Task.FromResult(EmailingFailures.Fail<EmailTemplateResponse>(snapshot.Errors));
        }

        var template = snapshot.Value.Find(query.Id);
        return Task.FromResult(template is null
            ? ResultExtensions.Failure<EmailTemplateResponse>(new NotFoundError("The email template was not found.", "EmailTemplate", query.Id))
            : ResultExtensions.Success(EmailingMappings.ToResponse(template)));
    }
}
