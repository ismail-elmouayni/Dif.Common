using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Application;

public sealed class AiOptionsFixture
{
    public AiMcpOptionsScenario Mcp() => new();

    public AiPolicyOptionsScenario Policy() => new();

    public AiProviderRegistrationsScenario Providers() => new();

    public AiOnboardingScenario Onboarding() => new();

    public AiModelCatalogScenario ModelCatalog() => new();
}

public sealed class AiMcpOptionsScenario
{
    private readonly AiMcpOptions _options = new()
    {
        Enabled = true,
        PublicBaseUrl = "https://mcp.example.test",
        WebBaseUrl = "https://app.example.test",
    };

    public AiMcpOptionsScenario Disabled()
    {
        _options.Enabled = false;
        return this;
    }

    public AiMcpOptionsScenario WithPublicBaseUrl(string url)
    {
        _options.PublicBaseUrl = url;
        return this;
    }

    public AiMcpOptionsScenario WithToolResultMaxChars(int value)
    {
        _options.Limits.ToolResultMaxChars = value;
        return this;
    }

    public IReadOnlyList<string> Validate() => AiOptionsValidation.ValidateMcp(_options);
}

public sealed class AiPolicyOptionsScenario
{
    private readonly AiPolicyOptions _options = new();

    public AiPolicyOptionsScenario WithUnavailable(params AiEffectLevel[] levels)
    {
        _options.Unavailable(levels);
        return this;
    }

    public AiPolicyOptionsScenario WithAlwaysConfirm(params AiEffectLevel[] levels)
    {
        _options.AlwaysConfirm(levels);
        return this;
    }

    public Dif.Common.AiHarness.Domain.Policy.AiPolicyRuleSet Build() => _options.BuildRuleSet();
}

public sealed class AiProviderRegistrationsScenario
{
    private readonly AiProviderRegistrations _registrations = new();

    public AiProviderRegistrationsScenario WithProvider(AiProviderDescriptor descriptor)
    {
        _registrations.Register(descriptor, _ => { });
        return this;
    }

    public AiProviderRegistrations Build() => _registrations;

    public static AiProviderDescriptor Custom(string id) => new(new AiProviderId(id), "Custom provider", AiProviderAuthMode.UserApiKey);
}

public sealed class AiOnboardingScenario
{
    private readonly AiOnboardingOptions _options = new();

    public AiOnboardingScenario WithOverride(string provider, string? displayName)
    {
        _options.Providers.Add(new AiOnboardingOverride { Provider = provider, DisplayName = displayName });
        return this;
    }

    public AiProviderOnboardingCatalog Build() => new(_options);
}

public sealed class AiModelCatalogScenario
{
    private readonly AiModelCatalogOptions _options = new();

    public AiModelCatalogScenario WithEntry(string provider, string modelId, bool? supportsToolCalling)
    {
        _options.Models.Add(new AiCatalogEntry { Provider = provider, ModelId = modelId, SupportsToolCalling = supportsToolCalling });
        return this;
    }

    public AiModelCatalog Build() => new(_options);
}
