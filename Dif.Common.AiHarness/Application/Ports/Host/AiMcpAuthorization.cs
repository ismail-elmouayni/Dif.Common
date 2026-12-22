namespace Dif.Common.AiHarness.Application.Ports;

/// <summary>A dynamically or manually registered external client, as the authorization server stores it.</summary>
public sealed record AiMcpClientRegistration(string DisplayName, IReadOnlyList<string> RedirectUris);

/// <summary>A registered external client: its identifier, the name it declared (not verified) and its redirection URIs.</summary>
public sealed record AiMcpClientInfo(string ClientId, string DisplayName, IReadOnlyList<string> RedirectUris);

/// <summary>
/// The OAuth side of external MCP access, implemented by the host over its authorization server. The package never sees the token store: it
/// registers and finds clients, creates an authorization per consent, revokes an authorization with its whole token tree, and lists or deletes
/// unused clients. Clients are public (no secret); PKCE is required by the host.
/// </summary>
public interface IAiMcpAuthorizationServer
{
    /// <summary>Registers a public client and returns its identifier.</summary>
    Task<string> RegisterClientAsync(AiMcpClientRegistration registration, CancellationToken cancellationToken);

    /// <summary>Registers a client with a known identifier (pre-registered clients). Calling it again for the same identifier changes nothing.</summary>
    Task EnsurePreregisteredClientAsync(string clientId, AiMcpClientRegistration registration, CancellationToken cancellationToken);

    Task<AiMcpClientInfo?> FindClientAsync(string clientId, CancellationToken cancellationToken);

    /// <summary>Creates the authorization of one consent (one client, one person, the scopes granted); the connection keeps its identifier.</summary>
    Task<string> CreateAuthorizationAsync(string clientId, string identitySubject, IReadOnlyList<string> scopes, CancellationToken cancellationToken);

    /// <summary>Ends an authorization and every access and refresh token issued under it. Calling it again is harmless.</summary>
    Task RevokeAuthorizationAsync(string authorizationId, CancellationToken cancellationToken);

    /// <summary>The number of clients without authorization, counted up to <paramref name="limit"/> (the registration cap never scans everything).</summary>
    Task<int> CountUnusedClientsAsync(int limit, CancellationToken cancellationToken);

    /// <summary>Identifiers of clients created before <paramref name="createdBefore"/> without authorization, at most <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<string>> ListUnusedClientIdsAsync(DateTimeOffset createdBefore, int limit, CancellationToken cancellationToken);

    Task DeleteClientAsync(string clientId, CancellationToken cancellationToken);
}

/// <summary>Fail-closed default: no client is known, so every MCP client request is refused.</summary>
public sealed class UnavailableAiMcpAuthorizationServer : IAiMcpAuthorizationServer
{
    public Task<string> RegisterClientAsync(AiMcpClientRegistration registration, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No MCP authorization server is configured by the host.");

    public Task EnsurePreregisteredClientAsync(string clientId, AiMcpClientRegistration registration, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No MCP authorization server is configured by the host.");

    public Task<AiMcpClientInfo?> FindClientAsync(string clientId, CancellationToken cancellationToken) =>
        Task.FromResult<AiMcpClientInfo?>(null);

    public Task<string> CreateAuthorizationAsync(string clientId, string identitySubject, IReadOnlyList<string> scopes, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No MCP authorization server is configured by the host.");

    public Task RevokeAuthorizationAsync(string authorizationId, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<int> CountUnusedClientsAsync(int limit, CancellationToken cancellationToken) => Task.FromResult(0);

    public Task<IReadOnlyList<string>> ListUnusedClientIdsAsync(DateTimeOffset createdBefore, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public Task DeleteClientAsync(string clientId, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Claim names of the access tokens issued for an external MCP connection. The host writes them; the package reads them.</summary>
public static class AiMcpClaims
{
    /// <summary>The identity subject of the member.</summary>
    public const string Subject = "sub";

    /// <summary>The space-separated granted scopes.</summary>
    public const string Scope = "scope";

    /// <summary>The identifier of the MCP connection. The package never trusts it alone: the user and tenant come from the connection row.</summary>
    public const string ConnectionId = "mcp_conn";
}

/// <summary>
/// Decides whether a token-endpoint grant (code exchange or refresh) of an MCP connection is still allowed, and records its last use. The host calls
/// it from its token handler and maps a denial to <c>invalid_grant</c>.
/// </summary>
public interface IAiMcpTokenGuard
{
    Task<bool> CheckGrantAsync(Guid connectionId, string identitySubject, CancellationToken cancellationToken);
}

/// <summary>Fail-closed default: every grant is denied.</summary>
public sealed class UnavailableAiMcpTokenGuard : IAiMcpTokenGuard
{
    public Task<bool> CheckGrantAsync(Guid connectionId, string identitySubject, CancellationToken cancellationToken) =>
        Task.FromResult(false);
}
