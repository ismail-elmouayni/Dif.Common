using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Policy.SuspendAi;

/// <summary>Suspends the assistant of the tenant: no new turn and no new action run until it is resumed. Transactional.</summary>
public sealed record SuspendAiCommand(Guid TenantId) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(SuspendAiCommand);
}
