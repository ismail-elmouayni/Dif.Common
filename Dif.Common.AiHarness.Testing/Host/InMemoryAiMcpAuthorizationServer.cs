using Dif.Common.AiHarness.Application.Ports;

namespace Dif.Common.AiHarness.Testing.Host;

/// <summary>An in-memory authorization server for MCP tests: clients, authorizations and their revocation state.</summary>
public sealed class InMemoryAiMcpAuthorizationServer : IAiMcpAuthorizationServer
{
    private readonly Dictionary<string, (AiMcpClientInfo Client, DateTimeOffset CreatedAt)> _clients = [];
    private readonly Dictionary<string, (string ClientId, string Subject, IReadOnlyList<string> Scopes)> _authorizations = [];
    private readonly HashSet<string> _revoked = [];
    private readonly TimeProvider _clock;
    private int _sequence;

    public InMemoryAiMcpAuthorizationServer(TimeProvider clock) => _clock = clock;

    public IReadOnlyCollection<string> RevokedAuthorizations => _revoked;

    public Task<string> RegisterClientAsync(AiMcpClientRegistration registration, CancellationToken cancellationToken)
    {
        var clientId = $"client-{Interlocked.Increment(ref _sequence)}";
        _clients[clientId] = (new AiMcpClientInfo(clientId, registration.DisplayName, registration.RedirectUris), _clock.GetUtcNow());
        return Task.FromResult(clientId);
    }

    public Task EnsurePreregisteredClientAsync(string clientId, AiMcpClientRegistration registration, CancellationToken cancellationToken)
    {
        if (!_clients.ContainsKey(clientId))
        {
            _clients[clientId] = (new AiMcpClientInfo(clientId, registration.DisplayName, registration.RedirectUris), _clock.GetUtcNow());
        }

        return Task.CompletedTask;
    }

    public Task<AiMcpClientInfo?> FindClientAsync(string clientId, CancellationToken cancellationToken) =>
        Task.FromResult(_clients.TryGetValue(clientId, out var entry) ? entry.Client : null);

    public Task<string> CreateAuthorizationAsync(string clientId, string identitySubject, IReadOnlyList<string> scopes, CancellationToken cancellationToken)
    {
        var authorizationId = $"authorization-{Interlocked.Increment(ref _sequence)}";
        _authorizations[authorizationId] = (clientId, identitySubject, scopes);
        return Task.FromResult(authorizationId);
    }

    public Task RevokeAuthorizationAsync(string authorizationId, CancellationToken cancellationToken)
    {
        _revoked.Add(authorizationId);
        return Task.CompletedTask;
    }

    public Task<int> CountUnusedClientsAsync(int limit, CancellationToken cancellationToken) =>
        Task.FromResult(Math.Min(limit, _clients.Keys.Count(id => !_authorizations.Values.Any(item => item.ClientId == id))));

    public Task<IReadOnlyList<string>> ListUnusedClientIdsAsync(DateTimeOffset createdBefore, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(_clients
            .Where(item => item.Value.CreatedAt < createdBefore && !_authorizations.Values.Any(auth => auth.ClientId == item.Key))
            .Select(item => item.Key)
            .Take(limit)
            .ToList());

    public Task DeleteClientAsync(string clientId, CancellationToken cancellationToken)
    {
        _clients.Remove(clientId);
        return Task.CompletedTask;
    }
}
