using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Connections.TestAiConnection;

/// <summary>
/// Tests a connection for one model: <see cref="ModelId"/> is the model to test, or the selected model when absent. The provider list is read again,
/// the model must be in it, and one tool-call probe runs on it. The verdict is stored per model. No business data is sent. Transactional, because the
/// outcome is stored on the connection.
/// </summary>
public sealed record TestAiConnectionCommand(AiProviderId Provider, string? ModelId = null) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(TestAiConnectionCommand);
}
