using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Connections.RefreshAiConnectionModels;

/// <summary>Reads the provider model list again with the stored key. Probe verdicts of models still listed are kept. Transactional.</summary>
public sealed record RefreshAiConnectionModelsCommand(AiProviderId Provider) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(RefreshAiConnectionModelsCommand);
}
