using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Connections.ListAiConnectionModels;

/// <summary>
/// The provider model list of the caller's connection, with each model's probe verdict. Served from the cache; the provider is asked only when no list
/// was read with the stored key yet (use <c>RefreshAiConnectionModelsCommand</c> to read it again on demand).
/// </summary>
public sealed record ListAiConnectionModelsQuery(AiProviderId Provider) : IQuery<AiConnectionModelsResponse>;
