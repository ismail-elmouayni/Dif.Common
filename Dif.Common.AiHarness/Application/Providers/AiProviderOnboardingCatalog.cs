using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>Onboarding metadata of one provider as offered to the user (guided key creation, billing notice).</summary>
public sealed record AiProviderOnboarding(
    AiProviderId Provider,
    string DisplayName,
    string KeyPageUrl,
    string KeyPrefixHint,
    string BillingNotice);

/// <summary>
/// Onboarding metadata of the built-in providers, so a user can be guided without configuration. The optional overrides of
/// <see cref="AiOnboardingOptions"/> replace single fields. A host adds its own providers through <see cref="Add"/>.
/// </summary>
public sealed class AiProviderOnboardingCatalog
{
    public const string DefaultBillingNotice =
        "API usage is billed separately by the provider, on top of any consumer subscription (Claude, ChatGPT or Gemini): "
        + "a subscription does not give access to the API and does not cover these costs.";

    private readonly List<AiProviderOnboarding> _providers = [];

    public AiProviderOnboardingCatalog(AiOnboardingOptions? overrides = null)
    {
        var byName = (overrides?.Providers ?? [])
            .Where(item => AiProviderId.TryParse(item.Provider, out _))
            .GroupBy(item => new AiProviderId(item.Provider))
            .ToDictionary(group => group.Key, group => group.Last());

        foreach (var defaults in Defaults())
        {
            _providers.Add(Apply(defaults, byName.GetValueOrDefault(defaults.Provider)));
        }
    }

    public IReadOnlyList<AiProviderOnboarding> List() => _providers;

    /// <summary>Adds the onboarding of a provider the host declared. A provider already listed is replaced.</summary>
    public void Add(AiProviderOnboarding onboarding)
    {
        _providers.RemoveAll(item => item.Provider.Equals(onboarding.Provider));
        _providers.Add(onboarding);
    }

    private static IReadOnlyList<AiProviderOnboarding> Defaults() =>
    [
        new(AiProviderId.Anthropic, AiBuiltInProviders.Anthropic.DisplayName, "https://platform.claude.com/settings/keys", "sk-ant-", DefaultBillingNotice),
        new(AiProviderId.OpenAI, AiBuiltInProviders.OpenAI.DisplayName, "https://platform.openai.com/api-keys", "sk-", DefaultBillingNotice),
        new(AiProviderId.Gemini, AiBuiltInProviders.Gemini.DisplayName, "https://aistudio.google.com/app/apikey", "AIza", DefaultBillingNotice),
    ];

    private static AiProviderOnboarding Apply(AiProviderOnboarding defaults, AiOnboardingOverride? item) => item is null
        ? defaults
        : defaults with
        {
            DisplayName = Value(item.DisplayName, defaults.DisplayName),
            KeyPageUrl = Value(item.KeyPageUrl, defaults.KeyPageUrl),
            KeyPrefixHint = Value(item.KeyPrefixHint, defaults.KeyPrefixHint),
            BillingNotice = Value(item.BillingNotice, defaults.BillingNotice),
        };

    private static string Value(string? overridden, string fallback) =>
        string.IsNullOrWhiteSpace(overridden) ? fallback : overridden;
}
