namespace Dif.Common.AiHarness.Providers;

using Dif.Common.AiHarness.Application.Providers;

/// <summary>
/// Keeps the conversation models of the Gemini model list. Speech (TTS), music (Lyria), native audio, live, image, embedding, AQA and Gemma models also declare
/// <c>generateContent</c>, but they cannot run a conversation with tools, so their ids are excluded by name. The probe of the connection test
/// remains the authority (AC-13).
/// </summary>
public static class GeminiModelFilter
{
    private static readonly string[] _excludedFragments =
    [
        "tts", "embedding", "image", "imagen", "veo", "aqa", "native-audio", "audio", "live", "gemma", "computer-use", "robotics", "lyria",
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
