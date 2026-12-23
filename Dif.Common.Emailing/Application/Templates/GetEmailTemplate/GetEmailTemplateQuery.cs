namespace Dif.Common.Emailing.Application.Templates.GetEmailTemplate;

using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;

public sealed record GetEmailTemplateQuery(string Id) : IQuery<EmailTemplateResponse>;
