using System.Resources;

namespace Dif.Common.AiHarness.Client.Texts;

/// <summary>
/// The host's texts of the client. A host adds a resource (its own <see cref="ResourceManager"/>, for example <c>AiTexts</c> of the host
/// application) and its keys win over the package keys, so a text is replaced or a language is added without any change to the package.
/// </summary>
public sealed class AiClientTextOptions
{
    private readonly List<ResourceManager> _additional = [];

    /// <summary>The host resources, consulted in registration order before the package resources.</summary>
    public IReadOnlyList<ResourceManager> AdditionalResources => _additional;

    /// <summary>Adds a host resource. Returns the same options for chaining.</summary>
    public AiClientTextOptions AddResources(ResourceManager resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        _additional.Add(resources);
        return this;
    }
}
