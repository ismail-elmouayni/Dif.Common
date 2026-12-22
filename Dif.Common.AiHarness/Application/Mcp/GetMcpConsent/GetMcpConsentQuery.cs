using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Mcp.GetMcpConsent;

/// <summary>What the consent page shows: the client's declared name (not verified), the tenants the caller can choose and the scopes requested.</summary>
public sealed record GetMcpConsentQuery(string ClientId, string IdentitySubject, IReadOnlyList<string> RequestedScopes) : IQuery<McpConsentView>;
