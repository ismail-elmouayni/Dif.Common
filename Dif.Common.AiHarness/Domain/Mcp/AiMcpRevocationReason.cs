namespace Dif.Common.AiHarness.Domain.Mcp;

/// <summary>Why an external MCP connection was revoked. The first reason is kept.</summary>
public enum AiMcpRevocationReason
{
    /// <summary>The member revoked the connection.</summary>
    User,

    /// <summary>The member lost access to the tenant (removed from it, or membership no longer active).</summary>
    MemberRemoved,
}
