using Dif.Common.AiHarness.Api;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Connections;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Local;
using Dif.Common.AiHarness.Mcp;
using Dif.Common.AiHarness.Providers;
using Dif.Common.AiHarness.Simulation;
using Dif.Common.UseCaseHandling.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Dif.Common.AiHarness.Hosting;

/// <summary>
/// Registers the harness: the handlers of the package through <c>AddHandlers</c> (the host also calls <c>AddMediatorPipeline</c>), the configured
/// options and their validation, the providers the host declared, the capability registry, the executor and its session factories, the turn gate,
/// the MCP services, the retention and the startup check. Configuration keys are the <c>Ai:*</c> keys of the host configuration. Ports the host must
/// implement (storage, identity, tenant, screen URLs, key protection) are not registered here: the startup check reports the missing ones.
/// </summary>
public static class AiHarnessRegistration
{
    /// <summary>The configuration key that runs the simulated provider (refused in Production).</summary>
    public const string SimulationSetting = "Ai:Provider:UseFake";

    public static IServiceCollection AddAiHarness(this IServiceCollection services, IConfiguration configuration, Action<AiHarnessOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(configure);
        var options = new AiHarnessOptions();
        BindConfiguration(configuration, options);
        configure(options);
        AiServerTexts.UseHostResources(options.Texts.AdditionalResources);
        AiServerTexts.UseDefaultCulture(options.DefaultCulture);

        var limits = options.Limits;
        var models = options.Models;
        var onboarding = options.Onboarding;
        var local = options.Local;
        var engine = configuration.GetSection(LocalAiEngineOptions.SectionName).Get<LocalAiEngineOptions>() ?? new LocalAiEngineOptions();
        var mcp = options.Mcp;
        var simulated = options.UseSimulatedProviders || configuration.GetValue<bool>(SimulationSetting);

        services.AddHandlers(typeof(AiHarnessRegistration).Assembly);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IOptions<AiProvidersOptions>>(Options.Create(options.ProviderEndpoints));
        services.AddSingleton(limits);
        services.AddSingleton(string.IsNullOrWhiteSpace(options.UntrustedDataSource)
            ? AiUntrustedDataSource.Default
            : new AiUntrustedDataSource(options.UntrustedDataSource));
        services.AddSingleton(models);
        services.AddSingleton(onboarding);
        services.AddSingleton(local);
        services.AddSingleton(engine);
        services.AddSingleton(mcp);
        services.AddSingleton(options.Retention);
        services.AddSingleton(options.Routes);
        services.AddSingleton(options.Prompt);
        services.AddSingleton(new AiSimulationSetting(simulated));
        services.AddSingleton(new AiTurnGate(local.MaxConcurrentTurns, local.QueueMax, TimeSpan.FromSeconds(local.QueueTimeoutSeconds)));
        services.AddSingleton(options.Policy.BuildRuleSet());
        services.AddSingleton(new AiCapabilityRegistry(options.Capabilities.Items));

        RegisterProviders(services, options, simulated);
        services.AddSingleton(new AiProviderOnboardingCatalog(onboarding));
        // The platform-managed provider is read from the descriptors, not from its adapter services: the simulated mode registers the scripted adapter
        // of every provider, and the local model stays in the catalog.
        var localProvider = options.Providers.Items
            .Where(registration => registration.Descriptor.AuthMode == AiProviderAuthMode.PlatformManaged)
            .Select(registration => (AiProviderId?)registration.Descriptor.Id)
            .FirstOrDefault();
        services.AddSingleton(_ => new AiModelCatalog(models, local, localProvider));
        services.AddSingleton<AiTurnRegistry>();
        services.AddScoped<AiModelListing>();
        services.AddScoped<AiToolExecutor>();
        services.AddScoped<AiToolResultLedger>();
        services.AddScoped<McpCallIdentity>();
        services.AddScoped<McpToolRefusalFactory>();
        services.AddScoped<AiMcpConsentFlow>();
        AddDefault(services, ServiceDescriptor.Scoped<IAiMcpTokenGuard, AiMcpTokenGuard>());
        services.AddScoped<IAiToolSessionFactory, DirectToolSessionFactory>();
        services.AddScoped<IAiToolSessionFactory, InternalMcpToolSessionFactory>();
        services.AddSingleton<IMcpRateLimiter, McpRateLimiter>();
        AddDefault(services, simulated
            ? ServiceDescriptor.Singleton<ILocalAiStatusProvider, FakeLocalAiStatusProvider>()
            : ServiceDescriptor.Singleton<ILocalAiStatusProvider, UnavailableLocalAiStatusProvider>());
        AddDefault(services, ServiceDescriptor.Scoped<IAiMembership, UnavailableAiMembership>());
        AddDefault(services, ServiceDescriptor.Scoped<IAiTenantDirectory, UnavailableAiTenantDirectory>());
        AddDefault(services, ServiceDescriptor.Scoped<IAiReviewer, UnavailableAiReviewer>());
        AddDefault(services, ServiceDescriptor.Scoped<IAiMcpAuthorizationServer, UnavailableAiMcpAuthorizationServer>());
        AddDefault(services, ServiceDescriptor.Scoped<IAiChangeScrubber, NoOpAiChangeScrubber>());
        AddDefault(services, ServiceDescriptor.Singleton<IAiMcpCallObserver, NoOpAiMcpCallObserver>());

        if (simulated)
        {
            services.AddSingleton<ScriptedAiProviderStore>();
        }

        services.AddHealthChecks().AddCheck<McpHealthCheck>(McpHealthCheck.Name, tags: [McpHealthCheck.Tag]);
        services.AddHostedService<AiHarnessStartupCheck>();
        services.AddHostedService<AiRetentionHostedService>();
        if (mcp.Enabled)
        {
            services.AddHostedService<McpPreregisteredClientsHostedService>();
        }

        return services;
    }

    /// <summary>
    /// Binds the <c>Ai:*</c> configuration sections into the option groups. It runs before the configure delegate, so a value set in code wins.
    /// </summary>
    private static void BindConfiguration(IConfiguration configuration, AiHarnessOptions options)
    {
        configuration.GetSection("Ai:Limits").Bind(options.Limits);
        configuration.GetSection("Ai:Onboarding").Bind(options.Onboarding);
        configuration.GetSection(LocalAiEngineOptions.SectionName).Bind(options.Local);
        configuration.GetSection("Ai:Mcp").Bind(options.Mcp);
        configuration.GetSection(AiProvidersOptions.SectionName).Bind(options.ProviderEndpoints);
        var entries = configuration.GetSection("Ai:Models").Get<List<AiCatalogEntry>>();
        if (entries is not null)
        {
            options.Models.Models.AddRange(entries);
        }
    }

    /// <summary>
    /// Adds a package default before any host registration of the same port. The container resolves the last registration of a service, and the
    /// default is inserted at the front of the list, so a host registration wins whether it was made before or after <c>AddAiHarness</c>. Each
    /// port has at most one default.
    /// </summary>
    private static void AddDefault(IServiceCollection services, ServiceDescriptor descriptor) => services.Insert(0, descriptor);

    private static void RegisterProviders(IServiceCollection services, AiHarnessOptions options, bool simulated)
    {
        foreach (var registration in options.Providers.Items)
        {
            if (simulated)
            {
                var id = registration.Descriptor.Id;
                services.AddTransient<IAiProviderAdapter>(sp => new ScriptedAiProviderAdapter(id, sp.GetRequiredService<ScriptedAiProviderStore>()));
            }
            else
            {
                registration.RegisterAdapter(services);
            }
        }

        var descriptors = options.Providers.Items.Select(registration => registration.Descriptor).Append(AiBuiltInProviders.ExternalMcp).ToList();
        services.AddSingleton(new AiProviderCatalog(descriptors));
    }
}

/// <summary>Whether the simulated provider is active (the option or <c>Ai:Provider:UseFake</c>).</summary>
public sealed record AiSimulationSetting(bool Enabled);
