using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Local;
using Dif.Common.AiHarness.Tests.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Time.Testing;

namespace Dif.Common.AiHarness.Tests.Local;

/// <summary>
/// Replays a local engine (OpenAI-compatible completions plus its health and model list): the probe and the adapter talk to a
/// <see cref="RecordingProviderHandler"/>, so each test sees the request the harness built and the state it derived.
/// </summary>
public sealed class LocalAiReplayFixture
{
    public const string ModelId = "local-model";

    public const string Sha256 = "abc123";

    public const string Endpoint = "http://engine.test/";

    public static readonly AiProviderId LocalProvider = new("LocalCompta");

    public static string Alias => $"{ModelId}@sha256:{Sha256}";

    public static LocalAiModelOptions ModelOptions() => new()
    {
        Enabled = true,
        Model = new LocalAiModelSettings { Id = ModelId, Revision = "rev-1", Quantization = "Q4", Sha256 = Sha256 },
        Probe = new LocalAiProbeOptions(),
    };

    public static LocalAiEngineOptions EngineOptions() => new() { Enabled = true, Endpoint = Endpoint };

    public LocalAiProbeScenario Probe() => new();

    public LocalAiAdapterScenario Adapter() => new();
}

/// <summary>Arranges the engine replies for one status probe and reads the state the probe derives.</summary>
public sealed class LocalAiProbeScenario
{
    private readonly RecordingProviderHandler _handler = new();
    private readonly AiTurnGate _gate = new(1, 0, TimeSpan.Zero);
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));
    private readonly LocalAiServiceProbe _probe;
    private IDisposable? _turnSlot;

    public LocalAiProbeScenario()
    {
        var client = new HttpClient(_handler) { BaseAddress = new Uri(LocalAiReplayFixture.Endpoint) };
        _probe = new LocalAiServiceProbe(
            new SingleClientFactory(client),
            LocalAiReplayFixture.ModelOptions(),
            LocalAiReplayFixture.EngineOptions(),
            new LocalAiProvider(LocalAiReplayFixture.LocalProvider),
            _gate,
            _clock);
    }

    public IReadOnlyList<RecordedRequest> Requests => _handler.Requests;

    /// <summary>The engine answers the health check with this status (503 while it loads).</summary>
    public LocalAiProbeScenario HealthReplies(int status)
    {
        _handler.Reply(status, "{}");
        return this;
    }

    /// <summary>The engine lists these model ids.</summary>
    public LocalAiProbeScenario ModelsListed(params string[] ids)
    {
        _handler.Reply(200, new JsonObject { ["data"] = new JsonArray(ids.Select(id => (JsonNode)new JsonObject { ["id"] = id }).ToArray()) }.ToJsonString());
        return this;
    }

    /// <summary>The one-token check answers with this status and body.</summary>
    public LocalAiProbeScenario ReadyCheckReplies(int status, string json)
    {
        _handler.Reply(status, json);
        return this;
    }

    /// <summary>Holds the single turn slot, as a running turn does.</summary>
    public LocalAiProbeScenario TurnRunning()
    {
        _turnSlot = _gate.TryAcquireNow();
        return this;
    }

    public Task<LocalAiObservation> GetStatusAsync() => _probe.GetStatusAsync(CancellationToken.None);

    private sealed class SingleClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }
}

/// <summary>Arranges the engine replies for one adapter call.</summary>
public sealed class LocalAiAdapterScenario
{
    private readonly RecordingProviderHandler _handler = new();
    private readonly LocalAiProviderAdapter _adapter;

    public LocalAiAdapterScenario()
    {
        var client = new HttpClient(_handler) { BaseAddress = new Uri(LocalAiReplayFixture.Endpoint) };
        _adapter = new LocalAiProviderAdapter(client, LocalAiReplayFixture.ModelOptions(), new LocalAiProvider(LocalAiReplayFixture.LocalProvider));
    }

    public IReadOnlyList<RecordedRequest> Requests => _handler.Requests;

    public LocalAiAdapterScenario Replying(int status, string json)
    {
        _handler.Reply(status, json);
        return this;
    }

    public Task<IReadOnlyList<string>> ListModelsAsync() => _adapter.ListModelIdsAsync(null, CancellationToken.None);

    public Task<AiChatResponse> CompleteAsync(string? apiKey = null, bool withTool = false) =>
        _adapter.CompleteAsync(
            apiKey,
            new AiChatRequest(
                LocalAiReplayFixture.ModelId,
                "You are a test assistant.",
                [new AiChatMessage(AiChatRole.User, [new AiTextPart("Hello")])],
                withTool ? [new AiToolDeclaration("list_items", "Lists items", new JsonObject { ["type"] = "object" })] : [],
                256),
            CancellationToken.None);
}
