using System.Net;
using System.Text.Json;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Providers;

namespace Dif.Common.AiHarness.Local;

/// <summary>
/// The status of the local engine, observed on demand and cached (15 s success, 3 s failure). It calls the engine only when a member asks for the
/// status or the health endpoint is read: nothing is probed at startup. While a turn holds the gate it does not probe: it answers the last
/// observation, or busy when there is none. <see cref="AiNames.LocalStates.Ready"/> needs a one-token completion that succeeded. The completion takes
/// a turn slot without waiting, so it is skipped while a turn runs.
/// </summary>
public sealed class LocalAiServiceProbe(
    IHttpClientFactory httpClients,
    LocalAiModelOptions options,
    LocalAiEngineOptions engine,
    LocalAiProvider provider,
    AiTurnGate gate,
    TimeProvider clock) : ILocalAiStatusProvider, IDisposable
{
    private readonly SemaphoreSlim _probing = new(1, 1);
    private CachedStatus? _cached;

    public async Task<LocalAiObservation> GetStatusAsync(CancellationToken cancellationToken)
    {
        if (gate.IsBusy)
        {
            return _cached?.Observation ?? Observation(AiNames.LocalStates.Busy, serviceReachable: true, clock.GetUtcNow());
        }

        if (Fresh() is { } fresh)
        {
            return fresh;
        }

        await _probing.WaitAsync(cancellationToken);
        try
        {
            if (Fresh() is { } rechecked)
            {
                return rechecked;
            }

            var probe = await ObserveAsync(cancellationToken);
            if (probe is null)
            {
                // A turn took the slot while the engine was listed: the one-token check is not run and the last observation stands.
                return _cached?.Observation ?? Observation(AiNames.LocalStates.Busy, serviceReachable: true, clock.GetUtcNow());
            }

            var state = LocalAiStatusClassifier.Classify(probe);
            var now = clock.GetUtcNow();
            var result = Observation(state, probe.Reachability == LocalAiReachability.Reachable, now);
            var ttl = state == AiNames.LocalStates.Ready ? options.Probe.SuccessCacheSeconds : options.Probe.FailureCacheSeconds;
            _cached = new CachedStatus(result, now.AddSeconds(ttl));
            return result;
        }
        finally
        {
            _probing.Release();
        }
    }

    public void Dispose() => _probing.Dispose();

    private LocalAiObservation? Fresh() => _cached is { } cached && clock.GetUtcNow() < cached.Expires ? cached.Observation : null;

    private sealed record CachedStatus(LocalAiObservation Observation, DateTimeOffset Expires);

    private LocalAiObservation Observation(string state, bool serviceReachable, DateTimeOffset checkedAt) => new(
        state,
        serviceReachable,
        state == AiNames.LocalStates.Ready,
        options.Model.Id,
        options.Model.Revision,
        options.Model.Quantization,
        engine.Engine,
        options.Selection != LocalAiSelection.Validated,
        checkedAt,
        AiServerTexts.Get($"Local.{state}"));

    /// <summary>The probe observation, or null when the one-token check had to be skipped because a turn holds the gate.</summary>
    private async Task<LocalAiProbeObservation?> ObserveAsync(CancellationToken cancellationToken)
    {
        var client = httpClients.CreateClient(LocalAiHttpClient.EngineClientName);
        var health = await ReachAsync(client, "health", cancellationToken);
        if (health.Reachability != LocalAiReachability.Reachable)
        {
            return new LocalAiProbeObservation(health.Reachability, false, false, false, LocalAiReadyCheck.NotRun);
        }

        if (health.Loading)
        {
            return new LocalAiProbeObservation(LocalAiReachability.Reachable, true, false, false, LocalAiReadyCheck.NotRun);
        }

        var models = await ModelIdsAsync(client, cancellationToken);
        if (models.Reachability != LocalAiReachability.Reachable)
        {
            return new LocalAiProbeObservation(models.Reachability, false, false, false, LocalAiReadyCheck.NotRun);
        }

        var alias = LocalAiProviderAdapter.EngineAlias(options);
        var listed = models.Ids.Any(id => id == options.Model.Id || id.StartsWith(options.Model.Id + "@", StringComparison.Ordinal));
        var matches = models.Ids.Contains(alias, StringComparer.Ordinal);
        if (!listed || !matches)
        {
            return new LocalAiProbeObservation(LocalAiReachability.Reachable, false, listed, matches, LocalAiReadyCheck.NotRun);
        }

        // The one-token check is a model call: it takes a turn slot without waiting, so it never runs beside a turn.
        using var slot = gate.TryAcquireNow();
        if (slot is null)
        {
            return null;
        }

        var check = await ReadyCheckAsync(client, cancellationToken);
        return new LocalAiProbeObservation(LocalAiReachability.Reachable, false, true, true, check);
    }

    private static async Task<(LocalAiReachability Reachability, bool Loading)> ReachAsync(HttpClient client, string path, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(path, cancellationToken);
            return response.StatusCode switch
            {
                HttpStatusCode.OK => (LocalAiReachability.Reachable, false),
                HttpStatusCode.ServiceUnavailable => (LocalAiReachability.Reachable, true),
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => (LocalAiReachability.Unauthorized, false),
                _ => (LocalAiReachability.Failed, false),
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return (LocalAiReachability.Unreachable, false);
        }
    }

    private static async Task<(LocalAiReachability Reachability, IReadOnlyList<string> Ids)> ModelIdsAsync(HttpClient client, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("v1/models", cancellationToken);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return (LocalAiReachability.Unauthorized, []);
            }

            if (!response.IsSuccessStatusCode)
            {
                return (LocalAiReachability.Failed, []);
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var ids = AiProviderHttp.Items(document.RootElement, "data")
                .Select(model => AiProviderHttp.ReadString(model, "id"))
                .Where(id => id.Length > 0)
                .ToList();
            return (LocalAiReachability.Reachable, ids);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            return (exception is JsonException ? LocalAiReachability.Failed : LocalAiReachability.Unreachable, []);
        }
    }

    /// <summary>One token from the real model. Its failure is classified by the kind the adapter gives and by the memory markers of the probe.</summary>
    private async Task<LocalAiReadyCheck> ReadyCheckAsync(HttpClient client, CancellationToken cancellationToken)
    {
        var adapter = new LocalAiProviderAdapter(client, options, provider);
        var request = new AiChatRequest(
            LocalAiProviderAdapter.EngineAlias(options),
            string.Empty,
            [new AiChatMessage(AiChatRole.User, [new AiTextPart("ping")])],
            [],
            1);
        try
        {
            await adapter.CompleteAsync(null, request, cancellationToken);
            return LocalAiReadyCheck.Succeeded;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (AiProviderException exception)
        {
            var text = $"{exception.Message} {exception.Diagnostic}";
            if (options.Probe.MemoryErrorMarkers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase)))
            {
                return LocalAiReadyCheck.MemoryError;
            }

            return exception.Kind == AiProviderErrorKind.Overloaded ? LocalAiReadyCheck.NoSlot : LocalAiReadyCheck.Failed;
        }
    }
}
