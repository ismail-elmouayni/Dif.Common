using System.Text.Json;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>
/// The public outcome of an external tool call: a result, a failure with its payload, or a structured refusal. Never an exception.
/// <see cref="ResultJson"/> is always the text the client receives: the untrusted-data envelope of a result, the failure payload, or the refusal as JSON.
/// </summary>
public sealed record McpToolOutcome(bool IsError, string? ResultJson, McpToolRefusal? Refusal)
{
    private static readonly JsonSerializerOptions _wire = new(JsonSerializerDefaults.Web);

    /// <summary>The images of a successful result, sent as image blocks after the text.</summary>
    public IReadOnlyList<AiImage> Images { get; init; } = [];

    public static McpToolOutcome Success(string resultJson) => new(false, resultJson, null);

    public static McpToolOutcome Refused(McpToolRefusal refusal) => new(true, JsonSerializer.Serialize(refusal, _wire), refusal);

    public static McpToolOutcome Failure(string payloadJson) => new(true, payloadJson, null);
}
