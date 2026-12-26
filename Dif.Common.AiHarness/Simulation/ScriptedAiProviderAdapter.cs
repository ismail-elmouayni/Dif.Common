using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Simulation;

/// <summary>
/// Deterministic provider for tests and the development environment. Keys with a prefix simulate a provider outcome without any script: <c>bad-</c>
/// is a refused key, <c>rate-</c> a quota, <c>timeout-</c> a timeout and <c>down-</c> an overload. Otherwise the next scripted step runs; with no step
/// queued, a tool probe named <c>ping</c> is answered with a call, and any other request with a short text. It never calls a network.
/// </summary>
public sealed class ScriptedAiProviderAdapter(AiProviderId provider, ScriptedAiProviderStore store) : IAiProviderAdapter
{
    public AiProviderId Provider => provider;

    public bool SupportsToolImages => true;

    /// <summary>As the real adapters: Claude and OpenAI search, Gemini does not.</summary>
    public bool SupportsWebSearch => provider.Equals(AiProviderId.Anthropic) || provider.Equals(AiProviderId.OpenAI);

    public Task<IReadOnlyList<string>> ListModelIdsAsync(string? apiKey, CancellationToken cancellationToken)
    {
        ThrowForKey(apiKey);
        if (store.TryTakeListError(provider, out var kind))
        {
            throw new AiProviderException(kind);
        }

        return Task.FromResult(store.ModelsOf(provider));
    }

    public Task<AiChatResponse> CompleteAsync(string? apiKey, AiChatRequest request, CancellationToken cancellationToken)
    {
        ThrowForKey(apiKey);
        store.Record(provider, request);
        var step = store.Dequeue(provider);
        if (step is not null)
        {
            return Task.FromResult(step(request));
        }

        var hasProbe = request.Tools.Any(tool => tool.Name == "ping");
        var response = hasProbe
            ? new AiChatResponse([new AiToolCallPart("call_probe", "ping", """{"value":"ok"}""")], new AiUsage(8, 4))
            : new AiChatResponse([new AiTextPart("Simulated answer.")], new AiUsage(8, 4));
        return Task.FromResult(response);
    }

    public Task<AiWebSearchAnswer> SearchWebAsync(string? apiKey, AiWebSearchRequest request, CancellationToken cancellationToken)
    {
        ThrowForKey(apiKey);
        return Task.FromResult(store.Search(provider, request));
    }

    private static void ThrowForKey(string? apiKey)
    {
        // A platform-managed call has no key, so there is no outcome to simulate.
        if (apiKey is null)
        {
            return;
        }

        if (apiKey.StartsWith("bad-", StringComparison.Ordinal))
        {
            throw new AiProviderException(AiProviderErrorKind.Auth);
        }

        if (apiKey.StartsWith("rate-", StringComparison.Ordinal))
        {
            throw new AiProviderException(AiProviderErrorKind.RateLimited);
        }

        if (apiKey.StartsWith("timeout-", StringComparison.Ordinal))
        {
            throw new AiProviderException(AiProviderErrorKind.Timeout);
        }

        if (apiKey.StartsWith("down-", StringComparison.Ordinal))
        {
            throw new AiProviderException(AiProviderErrorKind.Overloaded);
        }
    }
}
