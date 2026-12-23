namespace Dif.Common.Emailing.Application.Templates.ListEmailTemplates;

using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;

public sealed record ListEmailTemplatesQuery : IQuery<IReadOnlyList<EmailTemplateResponse>>;
