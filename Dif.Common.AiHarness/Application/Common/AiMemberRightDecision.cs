using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Application.Common;

/// <summary>The member's own right as a policy decision: forbidden during an impersonation, without the read right, or without the write right when one is needed.</summary>
public static class AiMemberRightDecision
{
    public static AiPolicyDecision Decide(AiMemberRights rights, bool requiresWrite)
    {
        if (rights.IsImpersonating || !rights.CanRead)
        {
            return AiPolicyDecision.Forbidden;
        }

        return requiresWrite && !rights.CanWrite ? AiPolicyDecision.Forbidden : AiPolicyDecision.Allowed;
    }
}
