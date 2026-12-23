namespace Dif.Common.Emailing.Application;

using Dif.Common.Emailing.Domain;

/// <summary>An immutable, validated view of the catalog. A send takes one snapshot, so its subject and bodies come from one version.</summary>
public sealed record EmailTemplateSnapshot(IReadOnlyList<EmailTemplate> Templates)
{
    public EmailTemplate? Find(string id) => Templates.FirstOrDefault(template => template.Id == id);
}
