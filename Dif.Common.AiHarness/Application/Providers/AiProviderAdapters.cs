using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>Selects the adapter of a provider. A provider without an adapter is never replaced by another one.</summary>
public static class AiProviderAdapters
{
    public static IAiProviderAdapter? Find(IEnumerable<IAiProviderAdapter> adapters, AiProviderId provider) =>
        adapters.FirstOrDefault(adapter => adapter.Provider.Equals(provider));
}
