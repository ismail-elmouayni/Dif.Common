using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>Monthly token consumption of a user and the check against the monthly budget of a connection.</summary>
public sealed class AiTokenBudget(IAiConnectionStore connections, TimeProvider clock)
{
    /// <summary>Adds the tokens of a completed call to the current month of the user. Non-positive counts are ignored.</summary>
    public async Task RecordUsageAsync(Guid userId, long tokens, CancellationToken cancellationToken)
    {
        if (tokens <= 0)
        {
            return;
        }

        var month = AiTokenUsage.MonthOf(clock.GetUtcNow());
        var usage = await connections.FindUsageAsync(userId, month, cancellationToken);
        if (usage is null)
        {
            var created = AiTokenUsage.Create(userId, month);
            if (created.IsFailed)
            {
                return;
            }

            usage = created.Value;
            connections.AddUsage(usage);
        }

        usage.Add(tokens);
    }

    /// <summary>True when the user has already consumed the monthly budget of the connection.</summary>
    public async Task<bool> IsExceededAsync(Guid userId, AiProviderConnection connection, CancellationToken cancellationToken)
    {
        var usage = await connections.FindUsageAsync(userId, AiTokenUsage.MonthOf(clock.GetUtcNow()), cancellationToken);
        return usage is not null && usage.IsOver(connection.MonthlyTokenBudget);
    }
}
