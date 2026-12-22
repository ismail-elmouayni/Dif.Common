namespace Dif.Common.AiHarness.Contracts;

/// <summary>The tenant's AI state for any member: enabled and suspension flags, allowed providers and the caller's own effective delegation.</summary>
public sealed record AiTenantStatusResponse(
    bool Enabled,
    bool Suspended,
    IReadOnlyList<string> AllowedProviders,
    IReadOnlyList<AiDelegationDto> Delegation,
    bool ExternalMcpAllowed = false);

/// <summary>One family and action level with the caller's effective decision (the minimum of policy and the caller's own rights).</summary>
public sealed record AiDelegationDto(string Family, string Level, string Decision);

/// <summary>The tenant AI policy for its administrator. <see cref="Rules"/> lists every family and level with its current decision.</summary>
public sealed record AiPolicyResponse(
    bool Enabled,
    DateTimeOffset? SuspendedAt,
    IReadOnlyList<string> AllowedProviders,
    IReadOnlyList<AiPolicyRuleDto> Rules,
    bool AllowExternalMcpClients = false);

/// <summary>A rule of the tenant AI policy for one family and action level. <see cref="Decision"/> is a policy decision name.</summary>
public sealed record AiPolicyRuleDto(string Family, string Level, string Decision);

/// <summary>Replaces the tenant AI policy. <see cref="AllowExternalMcpClients"/> null leaves the setting unchanged.</summary>
public sealed record UpdateAiPolicyRequest(
    bool Enabled,
    IReadOnlyList<string> AllowedProviders,
    IReadOnlyList<AiPolicyRuleDto> Rules,
    bool? AllowExternalMcpClients = null);
