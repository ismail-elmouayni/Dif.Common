namespace Dif.Common.Emailing.Application.Templates.ListEmailTemplates;

using Dif.Common.ResultExtensions;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;
using FluentResults;

public sealed class ListEmailTemplatesQueryHandler(IEmailTemplateCatalog catalog)
    : IQueryHandler<ListEmailTemplatesQuery, IReadOnlyList<EmailTemplateResponse>>
{
    public Task<Result<IReadOnlyList<EmailTemplateResponse>>> HandleAsync(ListEmailTemplatesQuery query, CancellationToken cancellationToken)
    {
        var snapshot = catalog.Current;
        if (snapshot.IsFailed)
        {
            return Task.FromResult(EmailingFailures.Fail<IReadOnlyList<EmailTemplateResponse>>(snapshot.Errors));
        }

        IReadOnlyList<EmailTemplateResponse> templates = snapshot.Value.Templates.Select(EmailingMappings.ToResponse).ToList();
        return Task.FromResult(ResultExtensions.Success(templates));
    }
}
