namespace Dif.Common.AiHarness.Providers;

using Dif.Common.AiHarness.Application.Providers;

/// <summary>
/// Keeps the chat and generation models of the OpenAI model list. The list also holds embeddings, speech, image, moderation and realtime models that
/// cannot run a conversation with tools, so their ids are excluded by name. The probe of the connection test remains the authority (AC-13).
/// </summary>
public static class OpenAiModelFilter
{
    private static readonly string[] _excludedFragments =
    [
        "embedding", "tts", "whisper", "dall-e", "moderation", "image", "audio", "realtime", "transcribe",
    ];

    public static bool IsChatCapable(string modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId))
        {
            return false;
        }

        return !_excludedFragments.Any(fragment => modelId.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }
}
