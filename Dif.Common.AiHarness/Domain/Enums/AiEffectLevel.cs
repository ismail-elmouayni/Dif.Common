namespace Dif.Common.AiHarness.Domain.Enums;

/// <summary>
/// What a capability does, from read-only to external effect. <see cref="Notify"/> is reserved and has no capability in v1 of the harness.
/// The order is the order of increasing effect.
/// </summary>
public enum AiEffectLevel
{
    Read,
    Notify,
    Propose,
    Prepare,
    Validate,
    Transmit,
}
