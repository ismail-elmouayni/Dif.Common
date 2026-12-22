namespace Dif.Common.AiHarness.Domain.Enums;

/// <summary>
/// Decision for one family and level. The numeric order is the restriction order: the minimum of two decisions is the effective one.
/// </summary>
public enum AiPolicyDecision
{
    Forbidden = 0,
    RequireConfirmation = 1,
    Allowed = 2,
}
