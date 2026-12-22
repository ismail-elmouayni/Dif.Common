using System.Resources;

namespace Dif.Common.AiHarness.Application.Options;

/// <summary>
/// The host's texts of the harness. The package texts are in <c>Resources/ServerTexts.resx</c> (French) and <c>ServerTexts.en.resx</c>. A host adds a
/// resource (its own <see cref="ResourceManager"/>, for example a host resource) and its keys win over the package keys, so a text is replaced
/// without any change to the package.
/// </summary>
public sealed class AiTextOptions
{
    private readonly List<ResourceManager> _additional = [];

    public IReadOnlyList<ResourceManager> AdditionalResources => _additional;

    public AiTextOptions AddResources(ResourceManager resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        _additional.Add(resources);
        return this;
    }
}
