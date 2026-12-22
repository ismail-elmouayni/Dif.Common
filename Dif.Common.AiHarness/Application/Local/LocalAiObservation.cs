namespace Dif.Common.AiHarness.Application.Local;

/// <summary>
/// One observation of the local service. It carries no credential, endpoint or digest. <see cref="ServiceReachable"/> tells the service apart from the
/// model: a started service with a model that is not ready is not a ready assistant. <see cref="State"/> is an
/// <see cref="Contracts.AiNames.LocalStates"/> value.
/// </summary>
public sealed record LocalAiObservation(
    string State,
    bool ServiceReachable,
    bool ModelReady,
    string? ModelId,
    string? ModelVersion,
    string? Quantization,
    string? Engine,
    bool Provisional,
    DateTimeOffset CheckedAt,
    string Message);
