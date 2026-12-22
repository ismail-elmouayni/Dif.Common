using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>MCP tool annotations derived from the effect level. Indicative for the client; the server never relies on them.</summary>
public sealed record McpToolAnnotations(bool ReadOnlyHint, bool DestructiveHint, bool IdempotentHint)
{
    public static McpToolAnnotations For(AiEffectLevel level) => level switch
    {
        AiEffectLevel.Read => new McpToolAnnotations(ReadOnlyHint: true, DestructiveHint: false, IdempotentHint: true),
        AiEffectLevel.Prepare or AiEffectLevel.Propose => new McpToolAnnotations(ReadOnlyHint: false, DestructiveHint: false, IdempotentHint: false),
        _ => new McpToolAnnotations(ReadOnlyHint: false, DestructiveHint: true, IdempotentHint: false),
    };
}
