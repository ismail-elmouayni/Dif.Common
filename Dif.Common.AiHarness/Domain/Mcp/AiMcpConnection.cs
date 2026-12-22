using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.ResultExtensions;
using FluentResults;

namespace Dif.Common.AiHarness.Domain.Mcp;

/// <summary>
/// One external AI client connection of a member for one tenant (aggregate root). Its scopes bound what the client can call; the effective rights
/// stay the minimum of the scopes, the tenant policy and the member's right, checked on every call by the executor. Not tenant-scoped on purpose:
/// the member lists connections across tenants, and isolation is enforced by explicit predicates in the store.
/// </summary>
public sealed class AiMcpConnection
{
    /// <summary>Lifetime of a connection, from its grant. After it, the connection is expired and the member must connect again.</summary>
    public const int LifetimeDays = 90;

    private readonly List<string> _grantedScopes = [];

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    /// <summary>The OAuth client identifier of the external client (the registered application).</summary>
    public string ClientId { get; private set; } = string.Empty;

    /// <summary>The client name the client declared. It is not verified and is shown as such.</summary>
    public string DeclaredClientName { get; private set; } = string.Empty;

    public IReadOnlyList<string> GrantedScopes => _grantedScopes;

    /// <summary>The authorization of the identity provider that holds the token tree, so that a revocation can end every token of the connection.</summary>
    public string AuthorizationId { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public AiMcpRevocationReason? RevokedReason { get; private set; }

    // Parameterless constructor reserved for persistence materialization; use Grant.
    private AiMcpConnection()
    {
    }

    /// <summary>
    /// Creates a connection once the member has consented for one tenant. Refuses any scope outside <see cref="AiMcpScopes.All"/>, duplicates are
    /// ignored, and <c>mcp:read</c> is required. The connection expires <see cref="LifetimeDays"/> days after its grant.
    /// </summary>
    public static Result<AiMcpConnection> Grant(
        Guid id,
        Guid userId,
        Guid tenantId,
        string clientId,
        string declaredClientName,
        IEnumerable<string> scopes,
        string authorizationId,
        DateTimeOffset now)
    {
        var requested = scopes.ToList();
        var unknown = requested.FirstOrDefault(scope => !AiMcpScopes.IsKnown(scope));
        if (unknown is not null)
        {
            return Result.Fail(AiErrors.McpScopeInvalid(unknown));
        }

        if (!requested.Contains(AiMcpScopes.Read, StringComparer.Ordinal))
        {
            return Result.Fail(AiErrors.McpReadScopeRequired());
        }

        var connection = new AiMcpConnection
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            ClientId = clientId,
            DeclaredClientName = declaredClientName,
            AuthorizationId = authorizationId,
            CreatedAt = now,
            ExpiresAt = now.AddDays(LifetimeDays),
        };
        connection._grantedScopes.AddRange(AiMcpScopes.All.Where(scope => requested.Contains(scope, StringComparer.Ordinal)));
        return Result.Ok(connection);
    }

    /// <summary>True when the connection is neither revoked nor past its expiry.</summary>
    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    /// <summary>
    /// Ends the connection. Idempotent: the first instant and the first reason are kept, a later call changes nothing.
    /// </summary>
    public void Revoke(AiMcpRevocationReason reason, DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevokedReason = reason;
    }

    /// <summary>Records a use of the connection by a call (the last-use column of the member's list).</summary>
    public void Touch(DateTimeOffset now)
    {
        if (LastUsedAt is null || now > LastUsedAt)
        {
            LastUsedAt = now;
        }
    }

    /// <summary>Whether the scopes allow a call of this effect level.</summary>
    public bool Allows(AiEffectLevel level) => AiMcpScopes.Allows(_grantedScopes, level);
}
