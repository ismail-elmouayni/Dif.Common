using System.Globalization;
using System.Text.Json;
using Dif.Common.AiHarness.Client.Texts;

namespace Dif.Common.AiHarness.Web.Presentation;

/// <summary>Pure helpers of the screens: logo and monogram of a provider, text fallbacks, dates and the tool-call label.</summary>
public static class AiViewHelpers
{
    /// <summary>The package path of a provider logo in the theme (<c>light</c> or <c>dark</c>), or null for a provider without logo.</summary>
    public static string? ProviderLogo(string? provider, string theme) => provider switch
    {
        "Anthropic" => $"_content/Dif.Common.AiHarness.Web/images/ai-claude-{theme}.svg",
        "OpenAI" => $"_content/Dif.Common.AiHarness.Web/images/ai-chatgpt-{theme}.svg",
        "Gemini" => $"_content/Dif.Common.AiHarness.Web/images/ai-gemini-{theme}.svg",
        _ => null,
    };

    /// <summary>The letter that stands for a provider without logo.</summary>
    public static string ProviderMonogram(string? provider) =>
        string.IsNullOrEmpty(provider) ? "?" : char.ToUpperInvariant(provider[0]).ToString(CultureInfo.InvariantCulture);

    /// <summary>The wire names of the policy decisions (the ones the policy and the delegation carry).</summary>
    public static class Decisions
    {
        public const string Allowed = "Allowed";
        public const string RequireConfirmation = "RequireConfirmation";
        public const string Forbidden = "Forbidden";
    }

    /// <summary>The text of a key, or the fallback when the key has no text (the texts answer the key itself for a missing one).</summary>
    public static string TextOr(this IAiTexts texts, string key, string fallback)
    {
        var text = texts[key];
        return text == key ? fallback : text;
    }

    /// <summary>A date and time in the current culture, short form.</summary>
    public static string FormatDateTime(DateTimeOffset value) => value.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    /// <summary>A date in the current culture.</summary>
    public static string FormatDate(DateTimeOffset value) => value.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);

    /// <summary>
    /// The capability named by a tool call's JSON envelope, as a label; the raw content when it has no capability. The label is read from the
    /// <c>capability.&lt;name&gt;</c> text when the host defines one.
    /// </summary>
    public static string ToolCallCapability(string content, IAiTexts texts)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.TryGetProperty("capability", out var name) && name.ValueKind == JsonValueKind.String)
            {
                var value = name.GetString() ?? string.Empty;
                return texts.TextOr($"capability.{value}", value);
            }
        }
        catch (JsonException)
        {
            // Not a JSON envelope: the content is shown as it is.
        }

        return content;
    }
}
