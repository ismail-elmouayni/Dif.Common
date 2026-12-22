using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Dif.Common.AiHarness.Local;

/// <summary>The platform-managed local assistant, registered as one more provider of the harness.</summary>
public static class AiLocalProviderRegistrationExtensions
{
    /// <summary>
    /// Adds the local assistant under the host's provider identifier (for example <c>AddLocal("LocalAssistant")</c>). It uses the same abstractions as the
    /// remote providers: an adapter, a probe as <see cref="ILocalAiStatusProvider"/>, and a health check. Nothing calls the engine at registration;
    /// the first observation happens on a status request or a turn. The options bind the <c>Ai:Local</c> section.
    /// </summary>
    public static AiProviderRegistrations AddLocal(this AiProviderRegistrations providers, string providerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        if (!AiProviderId.TryParse(providerId, out var id))
        {
            throw new ArgumentException($"'{providerId}' is not a valid provider identifier.", nameof(providerId));
        }

        var descriptor = new AiProviderDescriptor(id, "Local assistant", AiProviderAuthMode.PlatformManaged);
        return providers.Register(descriptor, services => AddLocalAssistant(services, id));
    }

    private static void AddLocalAssistant(IServiceCollection services, AiProviderId id)
    {
        services.AddSingleton(new LocalAiProvider(id));
        services.AddHttpClient(LocalAiHttpClient.EngineClientName, (serviceProvider, client) =>
                LocalAiHttpClient.Configure(client, serviceProvider.GetRequiredService<LocalAiEngineOptions>()))
            .RemoveAllLoggers();
        services.AddSingleton<LocalAiServiceProbe>();
        services.Replace(ServiceDescriptor.Singleton<ILocalAiStatusProvider>(serviceProvider =>
            serviceProvider.GetRequiredService<LocalAiServiceProbe>()));
        services.AddTransient<IAiProviderAdapter>(serviceProvider => new LocalAiProviderAdapter(
            serviceProvider.GetRequiredService<IHttpClientFactory>().CreateClient(LocalAiHttpClient.EngineClientName),
            serviceProvider.GetRequiredService<LocalAiModelOptions>(),
            serviceProvider.GetRequiredService<LocalAiProvider>()));
        services.AddHealthChecks().AddCheck<LocalAiHealthCheck>(LocalAiHealthCheck.Name, tags: [LocalAiHealthCheck.Tag]);
    }
}
