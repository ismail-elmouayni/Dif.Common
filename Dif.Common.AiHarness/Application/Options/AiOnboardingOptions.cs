namespace Dif.Common.AiHarness.Application.Options;

/// <summary>
/// Optional overrides of the provider onboarding texts (<c>Ai:Onboarding</c>). Nothing is required: every field defaults to the built-in value, and
/// an unknown provider name is ignored.
/// </summary>
public sealed class AiOnboardingOptions
{
    public List<AiOnboardingOverride> Providers { get; set; } = [];
}

/// <summary>One provider override. A null field keeps the built-in value.</summary>
public sealed class AiOnboardingOverride
{
    public string Provider { get; set; } = string.Empty;

    public string? DisplayName { get; set; }

    public string? KeyPageUrl { get; set; }

    public string? KeyPrefixHint { get; set; }

    public string? BillingNotice { get; set; }
}
