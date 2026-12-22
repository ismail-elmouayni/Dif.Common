using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.ResultExtensions.Errors;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>
/// The consent of a member for one external client and one tenant. The member chooses among the tenants the directory lists for the subject; the
/// membership is checked again at the grant. One connection exists per (member, client, tenant): a new consent ends the previous connections with their
/// authorizations and their tokens.
/// </summary>
public sealed class AiMcpConsentFlow(
    IAiMcpAuthorizationServer server,
    IAiMembership membership,
    IAiTenantDirectory tenants,
    IAiMcpConnectionStore connections,
    IAiAuditStore audit,
    TimeProvider clock)
{
    /// <summary>The client's declared name and the tenants the subject can choose; null when the client is unknown.</summary>
    public async Task<McpConsentView?> ViewAsync(string clientId, string identitySubject, IReadOnlyList<string> scopes, CancellationToken cancellationToken)
    {
        var client = await server.FindClientAsync(clientId, cancellationToken);
        if (client is null)
        {
            return null;
        }

        var accessible = await tenants.ListAccessibleTenantsAsync(identitySubject, cancellationToken);
        var choices = accessible
            .Select(tenant => new McpConsentTenant(tenant.TenantId, tenant.Name, tenant.CanAdministrate ? AiServerTexts.Get("Consent.Role.Administrator") : AiServerTexts.Get("Consent.Role.Member")))
            .ToList();
        return new McpConsentView(client.ClientId, client.DisplayName, choices, scopes);
    }

    /// <summary>Creates the connection for the member, the client and the tenant, after the membership and the client have been checked.</summary>
    public async Task<Result<Guid>> GrantAsync(
        Guid userId,
        string identitySubject,
        Guid tenantId,
        string clientId,
        IReadOnlyList<string> scopes,
        CancellationToken cancellationToken)
    {
        var rights = await membership.FindActiveMemberRightsAsync(identitySubject, tenantId, cancellationToken);
        if (rights is null)
        {
            return Result.Fail<Guid>(new NotFoundError("The tenant was not found.", "Tenant", tenantId.ToString()));
        }

        var client = await server.FindClientAsync(clientId, cancellationToken);
        if (client is null)
        {
            return Result.Fail<Guid>(new ValidationError("The client is unknown or not registered.", "ClientId"));
        }

        var authorizationId = await server.CreateAuthorizationAsync(clientId, identitySubject, scopes, cancellationToken);
        var now = clock.GetUtcNow();
        var granted = AiMcpConnection.Grant(Guid.NewGuid(), userId, tenantId, clientId, client.DisplayName, scopes, authorizationId, now);
        if (granted.IsFailed)
        {
            await server.RevokeAuthorizationAsync(authorizationId, cancellationToken);
            return Result.Fail<Guid>(granted.Errors);
        }

        foreach (var replaced in await connections.ListUnrevokedForClientAsync(userId, tenantId, clientId, cancellationToken))
        {
            replaced.Revoke(AiMcpRevocationReason.User, now);
            await server.RevokeAuthorizationAsync(replaced.AuthorizationId, cancellationToken);
            audit.Record(tenantId, "ai.mcp_revoke", "AiMcpConnection", replaced.Id.ToString(), "{\"reason\":\"user\"}");
        }

        connections.Add(granted.Value);
        audit.Record(tenantId, "ai.mcp_connect", "AiMcpConnection", granted.Value.Id.ToString(), $"{{\"scopes\":{granted.Value.GrantedScopes.Count}}}");
        return Result.Ok(granted.Value.Id);
    }
}

/// <summary>What the consent page shows: the client's declared name (not verified), the tenants the caller can choose and the scopes requested.</summary>
public sealed record McpConsentView(string ClientId, string ClientName, IReadOnlyList<McpConsentTenant> Tenants, IReadOnlyList<string> Scopes);

/// <summary>A tenant the caller can choose for the consent, with the caller's role in it.</summary>
public sealed record McpConsentTenant(Guid TenantId, string Name, string Role);
