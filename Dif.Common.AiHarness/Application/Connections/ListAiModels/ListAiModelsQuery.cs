using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Connections.ListAiModels;

/// <summary>Lists the configured model catalog of the registered providers. Models without tool calling are returned with <c>compatible=false</c>.</summary>
public sealed record ListAiModelsQuery : IQuery<IReadOnlyList<AiModelResponse>>;
