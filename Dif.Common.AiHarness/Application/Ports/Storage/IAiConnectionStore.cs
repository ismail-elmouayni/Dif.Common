using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Ports.Storage;

/// <summary>
/// Personal provider connections and monthly token usage. Both are user-scoped, not tenant-scoped: every method takes the user explicitly and
/// never reads another user's row. The store only sees the key as ciphertext.
/// </summary>
public interface IAiConnectionStore
{
    Task<AiProviderConnection?> FindAsync(Guid userId, AiProviderId provider, CancellationToken cancellationToken);

    Task<IReadOnlyList<AiProviderConnection>> ListAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The user's token usage for a month (<c>yyyy-MM</c>), or null when none was recorded.</summary>
    Task<AiTokenUsage?> FindUsageAsync(Guid userId, string month, CancellationToken cancellationToken);

    void Add(AiProviderConnection connection);

    void Remove(AiProviderConnection connection);

    void AddUsage(AiTokenUsage usage);
}
