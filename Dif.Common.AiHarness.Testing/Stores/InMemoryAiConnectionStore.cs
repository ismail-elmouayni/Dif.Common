using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Testing.Stores;

/// <summary>In-memory <see cref="IAiConnectionStore"/> for tests and the test host. Reads return the stored instances.</summary>
public sealed class InMemoryAiConnectionStore : IAiConnectionStore
{
    private readonly List<AiProviderConnection> _connections = [];
    private readonly List<AiTokenUsage> _usages = [];

    public IReadOnlyList<AiProviderConnection> Connections => _connections;

    public IReadOnlyList<AiTokenUsage> Usages => _usages;

    public Task<AiProviderConnection?> FindAsync(Guid userId, AiProviderId provider, CancellationToken cancellationToken) =>
        Task.FromResult(_connections.FirstOrDefault(item => item.UserId == userId && item.Provider.Equals(provider)));

    public Task<IReadOnlyList<AiProviderConnection>> ListAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AiProviderConnection>>(_connections.Where(item => item.UserId == userId).ToList());

    public Task<AiTokenUsage?> FindUsageAsync(Guid userId, string month, CancellationToken cancellationToken) =>
        Task.FromResult(_usages.FirstOrDefault(item => item.UserId == userId && item.Month == month));

    public void Add(AiProviderConnection connection) => _connections.Add(connection);

    public void Remove(AiProviderConnection connection) => _connections.Remove(connection);

    public void AddUsage(AiTokenUsage usage) => _usages.Add(usage);
}
