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

    /// <summary>The package path of the square logo of a provider, or null for a provider without logo. The name is written next to it.</summary>
    public static string? ProviderMark(string? provider) => provider switch
    {
        "Anthropic" => "_content/Dif.Common.AiHarness.Web/images/ai-claude-mark.png",
        "OpenAI" => "_content/Dif.Common.AiHarness.Web/images/ai-chatgpt-mark.png",
        "Gemini" => "_content/Dif.Common.AiHarness.Web/images/ai-gemini-mark.png",
        _ => null,
    };

    /// <summary>The provider whose logo stands for an external client, read from the name the client declares; null for any other client.</summary>
    public static string? ClientMarkProvider(string? clientName) => clientName switch
    {
        null => null,
        _ when clientName.Contains("claude", StringComparison.OrdinalIgnoreCase) => "Anthropic",
        _ when clientName.Contains("chatgpt", StringComparison.OrdinalIgnoreCase)
            || clientName.Contains("openai", StringComparison.OrdinalIgnoreCase) => "OpenAI",
        _ => null,
    };

    /// <summary>The first letter of a name, for a provider or a client without logo. The name can come from outside: a whole character is kept.</summary>
    public static string ProviderMonogram(string? provider) =>
        string.IsNullOrWhiteSpace(provider) ? "?" : StringInfo.GetNextTextElement(provider.TrimStart()).ToUpperInvariant();

    /// <summary>The tab named by the fragment of an address (<c>#mcp</c>), or the fallback.</summary>
    /// <param name="uri">The address of the page.</param>
    /// <param name="tabs">The tab identifier of each fragment, without the number sign.</param>
    /// <param name="fallback">The tab of an address without a known fragment.</param>
    public static string TabFromFragment(string uri, IReadOnlyDictionary<string, string> tabs, string fallback)
    {
        ArgumentNullException.ThrowIfNull(uri);
        ArgumentNullException.ThrowIfNull(tabs);
        var at = uri.IndexOf('#', StringComparison.Ordinal);
        return at >= 0 && tabs.TryGetValue(uri[(at + 1)..], out var tab) ? tab : fallback;
    }

    /// <summary>A label used as a sentence: its first letter is a capital.</summary>
    public static string Capitalize(string text) =>
        string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0], CultureInfo.CurrentUICulture) + text[1..];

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
