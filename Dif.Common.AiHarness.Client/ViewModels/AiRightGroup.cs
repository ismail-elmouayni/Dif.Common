using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>What the rights of a group let the assistant do.</summary>
public enum AiRightGroupKind
{
    /// <summary>Reading (the <c>Read</c> level).</summary>
    Consult,

    /// <summary>Work that commits to nothing (the <c>Notify</c>, <c>Propose</c> and <c>Prepare</c> levels).</summary>
    Prepare,

    /// <summary>Acts that commit the tenant (the <c>Validate</c> and <c>Transmit</c> levels): a person always confirms.</summary>
    Validate,
}

/// <summary>The rights of one group, in the order of the server. There is one rule per family and level pair that exists.</summary>
public sealed record AiRightGroup(AiRightGroupKind Kind, IReadOnlyList<AiPolicyRuleDto> Rules);
