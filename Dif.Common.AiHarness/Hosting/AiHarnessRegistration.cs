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
        configure(options);
        AiServerTexts.UseHostResources(options.Texts.AdditionalResources);
        AiServerTexts.UseDefaultCulture(options.DefaultCulture);

        var limits = configuration.GetSection("Ai:Limits").Get<AiLimitsOptions>() ?? options.Limits;
        var models = new AiModelCatalogOptions { Models = configuration.GetSection("Ai:Models").Get<List<AiCatalogEntry>>() ?? [] };
        var onboarding = configuration.GetSection("Ai:Onboarding").Get<AiOnboardingOptions>() ?? options.Onboarding;
        var local = configuration.GetSection(LocalAiEngineOptions.SectionName).Get<LocalAiModelOptions>() ?? new LocalAiModelOptions();
        var engine = configuration.GetSection(LocalAiEngineOptions.SectionName).Get<LocalAiEngineOptions>() ?? new LocalAiEngineOptions();
        var mcp = configuration.GetSection("Ai:Mcp").Get<AiMcpOptions>() ?? options.Mcp;
        var simulated = options.UseSimulatedProviders || configuration.GetValue<bool>(SimulationSetting);

        services.AddHandlers(typeof(AiHarnessRegistration).Assembly);
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<AiProvidersOptions>().Bind(configuration.GetSection(AiProvidersOptions.SectionName));
        services.AddSingleton(limits);
        services.AddSingleton(string.IsNullOrWhiteSpace(options.UntrustedDataSource)
            ? AiUntrustedDataSource.Default
            : new AiUntrustedDataSource(options.UntrustedDataSource));
        services.AddSingleton(models);
        services.AddSingleton(onboarding);
        services.AddSingleton(local);
        services.AddSingleton(engine);
        services.AddSingleton(mcp);
        services.AddSingleton(options.Routes);
        services.AddSingleton(options.Prompt);
        services.AddSingleton(new AiSimulationSetting(simulated));
        services.AddSingleton(new AiTurnGate(local.MaxConcurrentTurns, local.QueueMax, TimeSpan.FromSeconds(local.QueueTimeoutSeconds)));
        services.AddSingleton(options.Policy.BuildRuleSet());
        services.AddSingleton(new AiCapabilityRegistry(options.Capabilities.Items));

        RegisterProviders(services, options, simulated);
        services.AddSingleton(new AiProviderOnboardingCatalog(onboarding));
        services.AddSingleton(sp => new AiModelCatalog(models, local, sp.GetService<LocalAiProvider>()?.Id));
        services.AddSingleton<AiTurnRegistry>();
        services.AddScoped<AiModelListing>();
        services.AddScoped<AiToolExecutor>();
        services.AddScoped<AiToolResultLedger>();
        services.AddScoped<McpCallIdentity>();
        services.AddScoped<McpToolRefusalFactory>();
        services.AddScoped<AiMcpConsentFlow>();
        services.Replace(ServiceDescriptor.Scoped<IAiMcpTokenGuard, AiMcpTokenGuard>());
        services.AddScoped<IAiToolSessionFactory, DirectToolSessionFactory>();
        services.AddScoped<IAiToolSessionFactory, InternalMcpToolSessionFactory>();
        services.AddSingleton<IMcpRateLimiter, McpRateLimiter>();
        services.TryAddSingleton<ILocalAiStatusProvider, UnavailableLocalAiStatusProvider>();
        services.TryAddScoped<IAiMembership, UnavailableAiMembership>();
        services.TryAddScoped<IAiTenantDirectory, UnavailableAiTenantDirectory>();
        services.TryAddScoped<IAiReviewer, UnavailableAiReviewer>();
        services.TryAddScoped<IAiMcpAuthorizationServer, UnavailableAiMcpAuthorizationServer>();
        services.TryAddScoped<IAiMcpTokenGuard, UnavailableAiMcpTokenGuard>();
        services.TryAddScoped<IAiChangeScrubber, NoOpAiChangeScrubber>();

        if (simulated)
        {
            services.AddSingleton<ScriptedAiProviderStore>();
            services.Replace(ServiceDescriptor.Singleton<ILocalAiStatusProvider, FakeLocalAiStatusProvider>());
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
