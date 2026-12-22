using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Connections.ListAiConnections;

/// <summary>Lists the caller's own connections. Only the key hint is returned, never the key.</summary>
public sealed record ListAiConnectionsQuery : IQuery<IReadOnlyList<AiConnectionResponse>>;
