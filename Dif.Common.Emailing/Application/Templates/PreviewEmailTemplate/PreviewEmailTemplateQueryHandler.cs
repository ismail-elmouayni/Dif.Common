namespace Dif.Common.Emailing.Application.Templates.PreviewEmailTemplate;

using Dif.Common.ResultExtensions;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Domain;
using FluentResults;

public sealed class PreviewEmailTemplateQueryHandler(IEmailTemplateCatalog catalog, IEmailingEnvironment environment)
    : IQueryHandler<PreviewEmailTemplateQuery, RenderedEmailResponse>
{
    public Task<Result<RenderedEmailResponse>> HandleAsync(PreviewEmailTemplateQuery query, CancellationToken cancellationToken)
    {
        var snapshot = catalog.Current;
        if (snapshot.IsFailed)
        {
            return Task.FromResult(EmailingFailures.Fail<RenderedEmailResponse>(snapshot.Errors));
        }

        var template = snapshot.Value.Find(query.Id);
        if (template is null)
        {
            return Task.FromResult(ResultExtensions.Failure<RenderedEmailResponse>(new NotFoundError("The email template was not found.", "EmailTemplate", query.Id)));
        }

        var context = EmailTemplateExecutionContext.Create(query.Values);
        if (context.IsFailed)
        {
            return Task.FromResult(EmailingFailures.Fail<RenderedEmailResponse>(context.Errors));
        }

        var rendered = template.Render(context.Value, allowHttpLinks: environment.IsDevelopment);
        return Task.FromResult(rendered.IsFailed
            ? EmailingFailures.Fail<RenderedEmailResponse>(rendered.Errors)
            : ResultExtensions.Success(EmailingMappings.ToResponse(rendered.Value)));
    }
}
