namespace Dif.Common.AiHarness.Domain.Enums;

/// <summary>Kind of a conversation message. The API exposes the snake_case names of the contracts.</summary>
public enum AiMessageKind
{
    User,
    Assistant,
    ToolCall,
    ToolResult,
    Confirmation,
    Proposal,
    Notice,
}
