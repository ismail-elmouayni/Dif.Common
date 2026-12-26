using System.Collections.Concurrent;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Simulation;

/// <summary>
/// The script of the simulated provider: queued responses per provider, the model ids it lists, and the requests it received. It is registered only
/// when the simulation is enabled (outside Production; see the startup check). Tests read and write it through the host services.
/// </summary>
public sealed class ScriptedAiProviderStore
{
    private readonly ConcurrentDictionary<AiProviderId, ConcurrentQueue<Func<AiChatRequest, AiChatResponse>>> _steps = new();
    private readonly ConcurrentDictionary<AiProviderId, IReadOnlyList<string>> _models = new();
    private readonly ConcurrentDictionary<AiProviderId, ConcurrentQueue<AiProviderErrorKind>> _listErrors = new();
    private readonly ConcurrentQueue<(AiProviderId Provider, AiChatRequest Request)> _requests = new();
    private readonly ConcurrentDictionary<AiProviderId, ConcurrentQueue<Func<AiWebSearchRequest, AiWebSearchAnswer>>> _searches = new();
    private readonly ConcurrentQueue<(AiProviderId Provider, AiWebSearchRequest Request)> _searchRequests = new();

    /// <summary>Queues one completion for the next call of the provider.</summary>
    public void Enqueue(AiProviderId provider, Func<AiChatRequest, AiChatResponse> step) =>
        _steps.GetOrAdd(provider, _ => new ConcurrentQueue<Func<AiChatRequest, AiChatResponse>>()).Enqueue(step);

    /// <summary>Queues a completion that calls one tool with the given arguments.</summary>
    public void EnqueueToolCall(AiProviderId provider, string name, string argumentsJson, string id = "call_1") =>
        Enqueue(provider, _ => new AiChatResponse([new AiToolCallPart(id, name, argumentsJson)], new AiUsage(10, 5)));

    /// <summary>Queues a plain text completion.</summary>
    public void EnqueueText(AiProviderId provider, string text, long inputTokens = 10, long outputTokens = 5) =>
        Enqueue(provider, _ => new AiChatResponse([new AiTextPart(text)], new AiUsage(inputTokens, outputTokens)));

    /// <summary>Queues the outcome of the next web search of the provider: an answer, or a failure thrown by the step.</summary>
    public void EnqueueSearch(AiProviderId provider, Func<AiWebSearchRequest, AiWebSearchAnswer> step) =>
        _searches.GetOrAdd(provider, _ => new ConcurrentQueue<Func<AiWebSearchRequest, AiWebSearchAnswer>>()).Enqueue(step);

    /// <summary>The web searches the provider received, in order.</summary>
    public IReadOnlyList<AiWebSearchRequest> SearchesOf(AiProviderId provider) =>
        _searchRequests.Where(entry => entry.Provider.Equals(provider)).Select(entry => entry.Request).ToList();

    /// <summary>Records a search and runs its scripted outcome; with none queued, the search finds nothing.</summary>
    public AiWebSearchAnswer Search(AiProviderId provider, AiWebSearchRequest request)
    {
        _searchRequests.Enqueue((provider, request));
        return _searches.TryGetValue(provider, out var queue) && queue.TryDequeue(out var step) ? step(request) : new AiWebSearchAnswer(string.Empty, [], AiUsage.None);
    }

    /// <summary>Queues a provider failure for the next call.</summary>
    public void EnqueueError(AiProviderId provider, AiProviderErrorKind kind) =>
        Enqueue(provider, _ => throw new AiProviderException(kind));

    /// <summary>Sets the model ids the provider lists.</summary>
    public void SetModels(AiProviderId provider, params string[] modelIds) => _models[provider] = modelIds;

    /// <summary>Makes the next model listing of the provider fail with the given kind (a key refused or a quota met while listing).</summary>
    public void EnqueueListError(AiProviderId provider, AiProviderErrorKind kind) =>
        _listErrors.GetOrAdd(provider, _ => new ConcurrentQueue<AiProviderErrorKind>()).Enqueue(kind);

    /// <summary>Takes the next queued listing failure of the provider, if any.</summary>
    public bool TryTakeListError(AiProviderId provider, out AiProviderErrorKind kind)
    {
        kind = default;
        return _listErrors.TryGetValue(provider, out var queue) && queue.TryDequeue(out kind);
    }

    public IReadOnlyList<string> ModelsOf(AiProviderId provider) =>
        _models.TryGetValue(provider, out var models) ? models : DefaultModels(provider);

    /// <summary>Takes the next scripted step of the provider, or null when none is queued.</summary>
    public Func<AiChatRequest, AiChatResponse>? Dequeue(AiProviderId provider) =>
        _steps.TryGetValue(provider, out var queue) && queue.TryDequeue(out var step) ? step : null;

    public void Record(AiProviderId provider, AiChatRequest request) => _requests.Enqueue((provider, request));

    /// <summary>The requests the provider received, in order.</summary>
    public IReadOnlyList<AiChatRequest> RequestsOf(AiProviderId provider) =>
        _requests.Where(entry => entry.Provider.Equals(provider)).Select(entry => entry.Request).ToList();

    public void Reset()
    {
        _steps.Clear();
        _models.Clear();
        _requests.Clear();
        _listErrors.Clear();
        _searches.Clear();
        _searchRequests.Clear();
    }

    /// <summary>Model ids a simulated provider lists when the test did not set any.</summary>
    public static IReadOnlyList<string> DefaultModels(AiProviderId provider)
    {
        if (provider.Equals(AiProviderId.Anthropic))
        {
            return ["claude-opus-5-5", "claude-sonnet-5-5", "claude-haiku-5-5"];
        }

        return provider.Equals(AiProviderId.OpenAI) ? ["fake-openai-model"] : provider.Equals(AiProviderId.Gemini) ? ["fake-gemini-model"] : ["simulated-model"];
    }
}
