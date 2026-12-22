using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

/// <summary>Scenario builders of the domain tests. Test classes only state the Arrange values and call one action.</summary>
public sealed class AiDomainFixture
{
    public AiProviderIdScenario ProviderId(string value) => new(value);

    public AiPolicyRuleSetScenario RuleSet() => new();

    public AiProviderConnectionScenario ProviderConnection() => new();
}

public sealed class AiProviderIdScenario(string value)
{
    public (bool Success, AiProviderId Id) TryParse() =>
        (AiProviderId.TryParse(value, out var id), id);

    public AiProviderId Create() => new(value);
}

/// <summary>Starts from the default rules; each With method states only what differs.</summary>
public sealed class AiPolicyRuleSetScenario
{
    private IEnumerable<AiEffectLevel> _unavailable = AiPolicyRuleSet.Default.UnavailableLevels;
    private IEnumerable<AiEffectLevel> _alwaysConfirmed = AiPolicyRuleSet.Default.AlwaysConfirmedLevels;
    private readonly List<(AiCapabilityFamily Family, AiEffectLevel Level)> _familyConfirmed = [];

    public AiPolicyRuleSetScenario WithCustomLevels(IEnumerable<AiEffectLevel> unavailable, IEnumerable<AiEffectLevel> alwaysConfirmed)
    {
        _unavailable = unavailable;
        _alwaysConfirmed = alwaysConfirmed;
        return this;
    }

    public AiPolicyRuleSetScenario WithFamilyConfirmation(AiCapabilityFamily family, AiEffectLevel level)
    {
        _familyConfirmed.Add((family, level));
        return this;
    }

    public AiPolicyRuleSet Build() => new(_unavailable, _alwaysConfirmed, _familyConfirmed);
}

public sealed class AiProviderConnectionScenario
{
    private static readonly DateTimeOffset _now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private AiProviderId _provider = AiProviderId.Anthropic;
    private string _apiKey = "sk-test-0000-wxyz";
    private string? _modelId = "model-a";
    private DateTimeOffset? _consentedAt = _now;

    public AiProviderConnectionScenario WithApiKey(string apiKey)
    {
        _apiKey = apiKey;
        return this;
    }

    public AiProviderConnectionScenario WithoutConsent()
    {
        _consentedAt = null;
        return this;
    }

    public AiProviderConnectionScenario WithoutModel()
    {
        _modelId = null;
        return this;
    }

    public (AiProviderConnection Connection, DateTimeOffset _now) Build()
    {
        var hint = AiProviderConnection.KeyHintOf(_apiKey).Value;
        var connection = AiProviderConnection.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            _provider,
            "ciphertext:" + _apiKey.Length,
            hint,
            _modelId,
            _consentedAt).Value;
        return (connection, _now);
    }

    public static DateTimeOffset At() => _now;
}
