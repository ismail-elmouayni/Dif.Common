using System.Collections;
using System.Globalization;
using System.Resources;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Testing.Host;

namespace Dif.Common.AiHarness.Tests.Texts;

/// <summary>Shared setup of the server text tests: the two shipped cultures, the resource key sets and the culture switches (restored after each call).</summary>
public sealed class AiServerTextsFixture
{
    public static readonly CultureInfo French = new("fr");

    public static readonly CultureInfo English = new("en");

    private static readonly ResourceManager _resources = new(AiServerTexts.BaseName, typeof(AiServerTexts).Assembly);

    /// <summary>The keys and values of one shipped file: French is the neutral file (the invariant culture), English its satellite.</summary>
    public IReadOnlyDictionary<string, string> ResourceSet(CultureInfo culture)
    {
        var file = culture.Name == French.Name ? CultureInfo.InvariantCulture : culture;
        var set = _resources.GetResourceSet(file, createIfNotExists: true, tryParents: false)!;
        return set.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!, StringComparer.Ordinal);
    }

    public string Text(string key, CultureInfo? culture = null) => AiServerTexts.Get(key, culture);

    public string ResultTooLarge(CultureInfo uiCulture, int maxChars) =>
        InUiCulture(uiCulture, () => AiToolError.ResultTooLarge(maxChars).Message);

    public string ConversationNotFound(CultureInfo uiCulture) =>
        InUiCulture(uiCulture, () => AiChatFailures.ConversationNotFound(Guid.Empty).Message);

    /// <summary>The refusal of an MCP call, written with the default culture whatever the request culture is.</summary>
    public string McpRefusal(string reason, CultureInfo requestCulture) =>
        InUiCulture(requestCulture, () => new McpToolRefusalFactory(new FakeAiScreenUrls())
            .Create(reason, "list_items", new AiCapabilityFamily("Reading"), AiEffectLevel.Read, Guid.Empty).Message);

    /// <summary>Runs an action with the default culture set to <paramref name="culture"/>, then restores the shipped default (French).</summary>
    public T WithDefaultCulture<T>(string culture, Func<T> action)
    {
        try
        {
            AiServerTexts.UseDefaultCulture(culture);
            return action();
        }
        finally
        {
            AiServerTexts.UseDefaultCulture("fr");
        }
    }

    /// <summary>Runs an action with the thread UI culture set to <paramref name="culture"/> (invariant for "no request culture"), then restores it.</summary>
    public T InUiCulture<T>(CultureInfo culture, Func<T> action)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = culture;
            return action();
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
