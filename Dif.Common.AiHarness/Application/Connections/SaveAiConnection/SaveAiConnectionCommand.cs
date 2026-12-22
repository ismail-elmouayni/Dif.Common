using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Connections.SaveAiConnection;

/// <summary>
/// Saves the caller's connection to a provider. A new <see cref="ApiKey"/> is trimmed, checked and listed with the provider before anything is stored:
/// a refused key stores nothing. <see cref="ModelId"/> is optional on the first save. A consent is required before the first data transfer to a
/// provider. Transactional.
/// </summary>
public sealed record SaveAiConnectionCommand(
    AiProviderId Provider,
    string? ApiKey,
    string? ModelId,
    int? MonthlyTokenBudget,
    bool AcceptDataSharing) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(SaveAiConnectionCommand);

    /// <summary>The key is never printed: the logging behavior writes each request with its text.</summary>
    public override string ToString() =>
        $"SaveAiConnectionCommand {{ Provider = {Provider}, ApiKey = {(ApiKey is null ? "<absent>" : "<redacted>")}, ModelId = {ModelId}, MonthlyTokenBudget = {MonthlyTokenBudget}, AcceptDataSharing = {AcceptDataSharing} }}";
}
