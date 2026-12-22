using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Connections.DeleteAiConnection;

/// <summary>Deletes the caller's connection and its protected key. Open conversations of that provider refuse new turns.</summary>
public sealed record DeleteAiConnectionCommand(AiProviderId Provider) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(DeleteAiConnectionCommand);
}
