namespace Dif.Common.Emailing.Application.Templates.UpdateEmailTemplate;

using Dif.Common.UseCaseHandling.Handlers;

/// <summary>Replaces one template's content if <see cref="Version"/> is still current. Bodies can carry links: <see cref="ToString"/> redacts them.</summary>
public sealed record UpdateEmailTemplateCommand(
    string Id,
    int? Version,
    string Name,
    string Subject,
    string TextBody,
    string HtmlBody,
    IReadOnlyList<string> RequiredKeys) : ICommand
{
    public string CommandType => nameof(UpdateEmailTemplateCommand);

    public override string ToString() =>
        $"UpdateEmailTemplateCommand {{ Id = {Id}, Version = {(Version is null ? "<absent>" : "<present>")}, Name = {Name}, Subject = <redacted>, TextBody = <redacted>, HtmlBody = <redacted>, RequiredKeys = {RequiredKeys.Count} }}";
}
