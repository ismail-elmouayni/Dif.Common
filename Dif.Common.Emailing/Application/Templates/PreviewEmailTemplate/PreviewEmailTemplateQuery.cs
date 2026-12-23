namespace Dif.Common.Emailing.Application.Templates.PreviewEmailTemplate;

using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;

/// <summary>Renders a template with the supplied values without sending. The values can carry links: <see cref="ToString"/> redacts them.</summary>
public sealed record PreviewEmailTemplateQuery(string Id, IReadOnlyDictionary<string, string> Values) : IQuery<RenderedEmailResponse>
{
    public override string ToString() => $"PreviewEmailTemplateQuery {{ Id = {Id}, Values = <redacted: {Values.Count} keys> }}";
}
