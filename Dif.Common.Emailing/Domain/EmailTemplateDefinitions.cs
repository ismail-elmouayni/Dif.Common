namespace Dif.Common.Emailing.Domain;

using System.Collections;

/// <summary>
/// The closed list of templates of the host, in catalog order. Templates are update-only, so each declared template always exists in the
/// catalog and no other identifier is accepted.
/// </summary>
public sealed class EmailTemplateDefinitions : IReadOnlyCollection<EmailTemplateDefinition>
{
    private readonly List<EmailTemplateDefinition> _definitions = [];

    public int Count => _definitions.Count;

    /// <summary>Declares a template. An identifier used twice or a key that is not a valid placeholder name is a host error and is refused.</summary>
    public EmailTemplateDefinitions Add(EmailTemplateDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(definition.Id))
        {
            throw new ArgumentException("An email template needs an identifier.", nameof(definition));
        }

        if (Find(definition.Id) is not null)
        {
            throw new ArgumentException($"The email template '{definition.Id}' is declared twice.", nameof(definition));
        }

        var invalid = definition.MandatoryKeys.Concat(definition.OptionalKeys).Concat(definition.LinkKeys)
            .FirstOrDefault(key => !TemplatePlaceholders.IsValidKey(key));
        if (invalid is not null)
        {
            throw new ArgumentException($"The key '{invalid}' of the email template '{definition.Id}' is not a valid placeholder name.", nameof(definition));
        }

        _definitions.Add(definition);
        return this;
    }

    public EmailTemplateDefinition? Find(string? id) =>
        _definitions.FirstOrDefault(definition => string.Equals(definition.Id, id, StringComparison.Ordinal));

    public IEnumerator<EmailTemplateDefinition> GetEnumerator() => _definitions.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
