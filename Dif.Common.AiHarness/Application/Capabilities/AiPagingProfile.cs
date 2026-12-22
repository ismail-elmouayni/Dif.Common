using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Options;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// The page size of the list tools for one channel. The chat keeps its defaults (10, at most 25): that cap is the one written in the shared capability
/// schemas and texts. Other channels take their sizes from their options. The same profile adapts the schema the client is shown and the schema its
/// arguments are validated against, so both always agree.
/// </summary>
public sealed record AiPagingProfile(int DefaultPageSize, int MaxPageSize)
{
    /// <summary>The chat profile, whose cap is the one declared in the shared capability schemas and texts.</summary>
    public static readonly AiPagingProfile Chat = new(10, 25);

    /// <summary>The external MCP profile, read from <c>Ai:Mcp:Limits:ToolPageSize</c> and <c>Ai:Mcp:Limits:ToolMaxPageSize</c>.</summary>
    public static AiPagingProfile ExternalMcp(McpLimitsOptions limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        return new AiPagingProfile(limits.ToolPageSize, limits.ToolMaxPageSize);
    }

    /// <summary>The capability text with the declared page cap replaced by this profile's cap (the external description text adaptation).</summary>
    public string AdaptText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Replace(CapPhrase(Chat.MaxPageSize), CapPhrase(MaxPageSize), StringComparison.Ordinal);
    }

    /// <summary>
    /// A copy of the schema whose page size follows this profile. Only a page size declared with the chat cap is adapted, and its description is adapted
    /// too; a fixed cap of another capability stays as declared.
    /// </summary>
    public JsonObject AdaptSchema(JsonObject schema)
    {
        ArgumentNullException.ThrowIfNull(schema);
        var copy = (JsonObject)schema.DeepClone();
        if (copy["properties"] is JsonObject properties
            && properties["pageSize"] is JsonObject pageSize
            && pageSize["maximum"] is JsonValue maximum
            && maximum.TryGetValue<int>(out var declared)
            && declared == Chat.MaxPageSize)
        {
            pageSize["maximum"] = MaxPageSize;
            if (pageSize["description"] is JsonValue description && description.TryGetValue<string>(out var text))
            {
                pageSize["description"] = AdaptText(text);
            }
        }

        return copy;
    }

    /// <summary>The French phrase of the page cap of the shared capability texts (the host's texts use this wording).</summary>
    private static string CapPhrase(int cap) => $"{cap} au plus";
}
