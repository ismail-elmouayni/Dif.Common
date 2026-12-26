using System.Text.Json;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Mcp;
using ModelContextProtocol.Protocol;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>
/// The one conversion between the registry and the SDK types: a capability becomes a tool, with or without the MCP annotations, and an outcome
/// becomes a call result. The internal turn server uses it without annotations; the external server adds the annotations that follow the effect
/// level. The text of a result is the same JSON the application layer produced, so every client reads the same content.
/// </summary>
public static class AiMcpToolMapping
{
    /// <summary>A capability as a tool. Annotations are added only for the external server.</summary>
    public static Tool ToTool(AiCapability capability, bool withAnnotations = false) => new()
    {
        Name = capability.Name,
        Description = capability.Description,
        InputSchema = JsonSerializer.SerializeToElement(capability.InputSchema),
        Annotations = withAnnotations ? Annotations(McpToolAnnotations.For(capability.Level)) : null,
    };

    /// <summary>A tool the application layer described for the external client, with its annotations.</summary>
    public static Tool ToTool(McpToolDescriptor descriptor) => new()
    {
        Name = descriptor.Name,
        Description = descriptor.Description,
        InputSchema = JsonSerializer.SerializeToElement(descriptor.InputSchema),
        Annotations = Annotations(McpToolAnnotations.For(descriptor.Level)),
    };

    /// <summary>The annotations of a level: read-only for reads, destructive for validation and transmission (indicative only, never a control).</summary>
    public static ToolAnnotations Annotations(McpToolAnnotations annotations) => new()
    {
        ReadOnlyHint = annotations.ReadOnlyHint,
        DestructiveHint = annotations.DestructiveHint,
        IdempotentHint = annotations.IdempotentHint,
        OpenWorldHint = false,
    };

    /// <summary>
    /// An outcome as a call result. A refusal or a failure is flagged with <c>IsError</c>, and its text is the structured refusal.
    /// </summary>
    public static CallToolResult ToCallResult(McpToolOutcome outcome) => new()
    {
        Content =
        [
            new TextContentBlock { Text = outcome.ResultJson ?? string.Empty },
            .. outcome.Images.Select(image => ImageContentBlock.FromBytes(image.Data, image.MediaType)),
        ],
        IsError = outcome.IsError,
    };
}
