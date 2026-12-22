using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Domain.Policy;

/// <summary>
/// The non-negotiable rules the host configures: levels that are not available at all, levels that always require a human confirmation, and
/// per-family confirmation overrides. The default set makes <see cref="AiEffectLevel.Notify"/> unavailable and confirms
/// <see cref="AiEffectLevel.Validate"/> and <see cref="AiEffectLevel.Transmit"/>. The domain stays pure because the set is passed in.
/// </summary>
public sealed class AiPolicyRuleSet
{
    private readonly HashSet<AiEffectLevel> _unavailable;
    private readonly HashSet<AiEffectLevel> _alwaysConfirmed;
    private readonly HashSet<(AiCapabilityFamily Family, AiEffectLevel Level)> _familyAlwaysConfirmed;

    public AiPolicyRuleSet(
        IEnumerable<AiEffectLevel> unavailableLevels,
        IEnumerable<AiEffectLevel> alwaysConfirmedLevels,
        IEnumerable<(AiCapabilityFamily Family, AiEffectLevel Level)>? familyAlwaysConfirmed = null)
    {
        _unavailable = [.. unavailableLevels];
        _alwaysConfirmed = [.. alwaysConfirmedLevels];
        _familyAlwaysConfirmed = familyAlwaysConfirmed is null ? [] : [.. familyAlwaysConfirmed];
    }

    /// <summary>The default rules: <see cref="AiEffectLevel.Notify"/> unavailable; <c>Validate</c> and <c>Transmit</c> always confirmed.</summary>
    public static AiPolicyRuleSet Default { get; } = new(
        [AiEffectLevel.Notify],
        [AiEffectLevel.Validate, AiEffectLevel.Transmit]);

    public IReadOnlyCollection<AiEffectLevel> UnavailableLevels => _unavailable;

    public IReadOnlyCollection<AiEffectLevel> AlwaysConfirmedLevels => _alwaysConfirmed;

    /// <summary>Whether the level has a capability in this harness configuration.</summary>
    public bool IsAvailable(AiEffectLevel level) => !_unavailable.Contains(level);

    /// <summary>Whether a rule of this family and level always requires a human confirmation: never <c>Allowed</c>.</summary>
    public bool RequiresConfirmation(AiCapabilityFamily family, AiEffectLevel level) =>
        _alwaysConfirmed.Contains(level) || _familyAlwaysConfirmed.Contains((family, level));

    /// <summary>Whether a level is always confirmed for every family.</summary>
    public bool IsAlwaysConfirmed(AiEffectLevel level) => _alwaysConfirmed.Contains(level);
}
