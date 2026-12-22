using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Local;
using Dif.Common.AiHarness.Providers;
using Dif.Common.AiHarness.Simulation;
using Dif.Common.UseCaseHandling.Pipeline;
using Dif.Common.UseCaseHandling.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Dif.Common.AiHarness.Hosting;

/// <summary>
/// Fails the host at start with the full list of problems: the host ports that are not registered (storage, identity, tenant, screen URLs, key
/// protection, mediator, unit of work), the invalid bound options (limits, MCP, providers, local engine and model), and the simulated provider in
/// Production, which is refused.
/// </summary>
public sealed class AiHarnessStartupCheck(IServiceProvider services, IHostEnvironment environment, AiSimulationSetting simulation) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var problems = new List<string>();
        problems.AddRange(MissingPorts());
        problems.AddRange(OptionProblems());
        if (simulation.Enabled && environment.IsProduction())
        {
            problems.Add("The simulated provider (Ai:Provider:UseFake or UseSimulatedProviders) is refused in Production.");
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException("The AI harness is not correctly configured: " + string.Join(" ", problems));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private IEnumerable<string> MissingPorts()
    {
        var mandatory = new[]
        {
            typeof(IMediator), typeof(IUnitOfWork), typeof(IAiHostContext), typeof(IAiScreenUrls), typeof(IAiSecretProtector),
            typeof(IAiConnectionStore), typeof(IAiConversationStore), typeof(IAiActionStore), typeof(IAiPolicyStore),
            typeof(IAiMcpConnectionStore), typeof(IAiAuditStore),
        };
        // The mandatory ports are mostly scoped (the mediator, the host context): they are resolved in a scope, never from the root provider.
        using var scope = services.CreateScope();
        return mandatory
            .Where(type => scope.ServiceProvider.GetService(type) is null)
            .Select(type => $"The host must register {type.Name}.")
            .ToList();
    }

    private IEnumerable<string> OptionProblems()
    {
        var problems = new List<string>();
        problems.AddRange(AiOptionsValidation.ValidateLimits(services.GetRequiredService<AiLimitsOptions>()));
        problems.AddRange(AiOptionsValidation.ValidateMcp(services.GetRequiredService<AiMcpOptions>()));
        var providers = services.GetService<IValidateOptions<AiProvidersOptions>>();
        if (providers is not null)
        {
            var result = providers.Validate(null, services.GetRequiredService<IOptions<AiProvidersOptions>>().Value);
            if (result.Failed)
            {
                problems.AddRange(result.Failures);
            }
        }

        if (services.GetService<LocalAiProvider>() is not null)
        {
            problems.AddRange(LocalAiModelOptionsValidator.Validate(services.GetRequiredService<LocalAiModelOptions>()));
            problems.AddRange(LocalAiEngineOptionsValidator.Validate(services.GetRequiredService<LocalAiEngineOptions>()));
        }

        return problems;
    }
}
