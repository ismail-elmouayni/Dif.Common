namespace Dif.Common.Emailing.Domain;

/// <summary>
/// What the host declares about one template: its identifier, the keys every version must declare, the keys a sender may supply without
/// breaking an older customized version, and the keys whose value is a link. A link value must be an absolute URL, and a link that is also
/// mandatory must appear in both the text and the HTML body. <see cref="LinkKeys"/> may name keys that are neither mandatory nor optional:
/// their value is checked whenever a customized version declares them.
/// </summary>
public sealed record EmailTemplateDefinition(
    string Id,
    IReadOnlyList<string> MandatoryKeys,
    IReadOnlyList<string> OptionalKeys,
    IReadOnlyList<string> LinkKeys)
{
    /// <summary>The links that must appear in both bodies.</summary>
    public IEnumerable<string> MandatoryLinkKeys => LinkKeys.Where(key => MandatoryKeys.Contains(key, StringComparer.Ordinal));
}
