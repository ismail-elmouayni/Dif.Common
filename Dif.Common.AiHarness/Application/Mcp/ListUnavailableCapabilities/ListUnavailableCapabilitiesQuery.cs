using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Mcp.ListUnavailableCapabilities;

/// <summary>The chat capabilities the connection cannot run: outside its scopes, forbidden by the policy, or above the member's right.</summary>
public sealed record ListUnavailableCapabilitiesQuery(Guid TenantId) : IQuery<IReadOnlyList<McpToolRefusal>>;
