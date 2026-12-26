namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>
/// The only seam to a model provider (one adapter per provider; a fake in tests). The API key is passed per call and is never stored by the
/// adapter or logged. Adapters translate their wire format to the neutral model and raise <see cref="AiProviderException"/> for failures.
/// </summary>
public interface IAiProviderAdapter
{
    /// <summary>The identifier of the provider this adapter serves.</summary>
    Domain.ValueObjects.AiProviderId Provider { get; }

    /// <summary>
    /// True when the adapter sends the images of a tool result (<see cref="AiToolResultPart.Images"/>). False by default: the model is then told that
    /// it cannot see them, so an adapter that ignores images never lets it pretend otherwise.
    /// </summary>
    bool SupportsToolImages => false;

    /// <summary>
    /// Lists the model ids the key can use. <paramref name="apiKey"/> is null for a platform-managed provider; keyed adapters reject null.
    /// </summary>
    Task<IReadOnlyList<string>> ListModelIdsAsync(string? apiKey, CancellationToken cancellationToken);

    /// <summary>
    /// Runs one completion with optional tool declarations and returns its text and tool calls. <paramref name="apiKey"/> is null for a
    /// platform-managed provider; keyed adapters reject null.
    /// </summary>
    Task<AiChatResponse> CompleteAsync(string? apiKey, AiChatRequest request, CancellationToken cancellationToken);
}
