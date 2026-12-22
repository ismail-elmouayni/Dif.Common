using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Connections.SetActiveAiConnection;

/// <summary>Makes one connection the active one; the other connections of the caller become inactive. Only a verified, tool-capable connection can be activated.</summary>
public sealed record SetActiveAiConnectionCommand(AiProviderId Provider) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(SetActiveAiConnectionCommand);
}
