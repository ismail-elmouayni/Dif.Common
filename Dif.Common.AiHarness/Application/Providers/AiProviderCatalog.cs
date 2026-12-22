using System.Diagnostics.CodeAnalysis;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>
/// The providers the host declared, by identifier. The executor and the chat read the authentication mode of a provider here, so no second rule
/// exists per provider. Built once at startup from the registrations.
/// </summary>
public sealed class AiProviderCatalog
{
    private readonly Dictionary<AiProviderId, AiProviderDescriptor> _byId;

    public AiProviderCatalog(IEnumerable<AiProviderDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(descriptors);
        _byId = descriptors.ToDictionary(descriptor => descriptor.Id);
    }

    public IReadOnlyCollection<AiProviderDescriptor> All => _byId.Values;

    public bool TryGet(AiProviderId id, [MaybeNullWhen(false)] out AiProviderDescriptor descriptor) =>
        _byId.TryGetValue(id, out descriptor);

    /// <summary>The authentication mode of a registered provider; a provider the host did not declare is refused by the caller.</summary>
    public AiProviderAuthMode AuthModeOf(AiProviderId id) =>
        _byId.TryGetValue(id, out var descriptor)
            ? descriptor.AuthMode
            : throw new InvalidOperationException($"The provider {id} is not registered.");
}
