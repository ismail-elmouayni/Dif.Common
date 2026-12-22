namespace Dif.Common.AiHarness.Contracts;

/// <summary>
/// State of the local assistant for a member. It carries no credential, no endpoint and no digest, and grants no right:
/// technical availability never allows a use on its own.
/// </summary>
public sealed record LocalAiStatusResponse(
    bool Offered,
    string State,
    string Message,
    bool ServiceReachable,
    bool ModelReady,
    string? ModelId,
    string? ModelVersion,
    string? Quantization,
    string? Engine,
    bool Provisional,
    bool EvaluationMode,
    bool Compatible,
    DateTimeOffset CheckedAt);
