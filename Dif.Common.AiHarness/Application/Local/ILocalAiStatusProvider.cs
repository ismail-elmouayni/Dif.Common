namespace Dif.Common.AiHarness.Application.Local;

/// <summary>
/// The cached readiness of the platform-managed local assistant, read before a turn so that a turn that cannot run ends with its reason and no model
/// call. The local harness implements it; <see cref="UnavailableLocalAiStatusProvider"/> is the fail-closed default.
/// </summary>
public interface ILocalAiStatusProvider
{
    Task<LocalAiObservation> GetStatusAsync(CancellationToken cancellationToken);
}
