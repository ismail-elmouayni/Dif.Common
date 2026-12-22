using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions;
using FluentResults;

namespace Dif.Common.AiHarness.Domain.Policy;

/// <summary>
/// The AI policy of one tenant, managed by its administrator (aggregate root). Created disabled with no rule, so nothing is granted by default,
/// not even reading. Levels the host marks as always confirmed can never be <see cref="AiPolicyDecision.Allowed"/>: they always need a human
/// confirmation. The non-negotiable rules come from the <see cref="AiPolicyRuleSet"/> passed in by the host.
/// </summary>
public sealed class TenantAiPolicy : ITenantScoped
{
    private readonly List<AiProviderId> _allowedProviders = [];
    private readonly List<AiPolicyRule> _rules = [];

    public Guid TenantId { get; private set; }

    public bool Enabled { get; private set; }

    public DateTimeOffset? SuspendedAt { get; private set; }

    /// <summary>
    /// Bumped by every policy mutation, rule changes included. The owned rules live in their own table, so without this counter a change to the
    /// rules alone would leave the owner row unmodified and a concurrent save would not be detected (concurrency token).
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Whether external MCP clients may act for the tenant's members with their own subscription. Forbidden by default: nothing is opened without the
    /// administrator's explicit choice.
    /// </summary>
    public bool AllowExternalMcpClients { get; private set; }

    public IReadOnlyList<AiProviderId> AllowedProviders => _allowedProviders;

    public IReadOnlyList<AiPolicyRule> Rules => _rules;

    // Parameterless constructor reserved for persistence materialization; use Create.
    private TenantAiPolicy()
    {
    }

    /// <summary>True when the policy lets the tenant's members use the assistant at all: enabled and not suspended.</summary>
    public bool IsOperational => Enabled && SuspendedAt is null;

    public static TenantAiPolicy Create(Guid tenantId) => new() { TenantId = tenantId };

    public void SetEnabled(bool enabled)
    {
        Enabled = enabled;
        Touch();
    }

    /// <summary>Opens or closes the external MCP access of the tenant. Closing it refuses every external call at once, without revoking connections.</summary>
    public void SetExternalMcpAccess(bool allowed)
    {
        AllowExternalMcpClients = allowed;
        Touch();
    }

    /// <summary>Suspends at once. Rights are kept, but every new action is stopped until <see cref="Resume"/>.</summary>
    public void Suspend(DateTimeOffset now)
    {
        SuspendedAt ??= now;
        Touch();
    }

    public void Resume()
    {
        SuspendedAt = null;
        Touch();
    }

    public void SetAllowedProviders(IEnumerable<AiProviderId> providers)
    {
        _allowedProviders.Clear();
        _allowedProviders.AddRange(providers.Distinct());
        Touch();
    }

    /// <summary>
    /// Sets one rule. Refuses a level the rule set marks unavailable, and <see cref="AiPolicyDecision.Allowed"/> for a level the rule set always
    /// confirms.
    /// </summary>
    public Result SetRule(AiCapabilityFamily family, AiEffectLevel level, AiPolicyDecision decision, AiPolicyRuleSet ruleSet)
    {
        var validated = Validate(family, level, decision, ruleSet);
        if (validated.IsFailed)
        {
            return validated;
        }

        _rules.RemoveAll(rule => rule.Family.Equals(family) && rule.Level == level);
        _rules.Add(new AiPolicyRule(family, level, decision));
        Touch();
        return Result.Ok();
    }

    /// <summary>Replaces every rule at once. Fails without change when one rule is invalid.</summary>
    public Result ReplaceRules(IEnumerable<AiPolicyRule> rules, AiPolicyRuleSet ruleSet)
    {
        var candidates = rules.ToList();
        foreach (var rule in candidates)
        {
            var validated = Validate(rule.Family, rule.Level, rule.Decision, ruleSet);
            if (validated.IsFailed)
            {
                return validated;
            }
        }

        _rules.Clear();
        _rules.AddRange(candidates.GroupBy(rule => (rule.Family, rule.Level)).Select(group => group.Last()));
        Touch();
        return Result.Ok();
    }

    /// <summary>The decision stored for a family and level, ignoring enablement and providers. Forbidden when no rule exists.</summary>
    public AiPolicyDecision RuleFor(AiCapabilityFamily family, AiEffectLevel level) =>
        _rules.FirstOrDefault(rule => rule.Family.Equals(family) && rule.Level == level)?.Decision ?? AiPolicyDecision.Forbidden;

    /// <summary>
    /// Whether the tenant admits the provider at all: the assistant is operational and the provider is switched on. An external MCP client is
    /// admitted by its own switch, never by the allowed list.
    /// </summary>
    public bool Admits(AiProviderId provider, AiProviderAuthMode authMode) =>
        IsOperational
        && (authMode == AiProviderAuthMode.ExternalClient
            ? AllowExternalMcpClients
            : _allowedProviders.Contains(provider));

    /// <summary>
    /// The policy decision for one provider, family and level. Forbidden when the policy is disabled, suspended or does not admit the provider.
    /// A level the rule set always confirms is capped at <see cref="AiPolicyDecision.RequireConfirmation"/> even if a stored rule says otherwise.
    /// </summary>
    public AiPolicyDecision Evaluate(
        AiProviderId provider,
        AiProviderAuthMode authMode,
        AiCapabilityFamily family,
        AiEffectLevel level,
        AiPolicyRuleSet ruleSet)
    {
        if (!Admits(provider, authMode) || !ruleSet.IsAvailable(level))
        {
            return AiPolicyDecision.Forbidden;
        }

        var decision = RuleFor(family, level);
        return ruleSet.RequiresConfirmation(family, level) && decision == AiPolicyDecision.Allowed
            ? AiPolicyDecision.RequireConfirmation
            : decision;
    }

    private void Touch() => Version++;

    private static Result Validate(AiCapabilityFamily family, AiEffectLevel level, AiPolicyDecision decision, AiPolicyRuleSet ruleSet)
    {
        if (!ruleSet.IsAvailable(level))
        {
            return Result.Fail(AiErrors.LevelNotAvailable(level.ToString()));
        }

        if (decision == AiPolicyDecision.Allowed && ruleSet.RequiresConfirmation(family, level))
        {
            return Result.Fail(AiErrors.AllowedNotPermitted(level.ToString()));
        }

        return Result.Ok();
    }
}
