using System.Text.Json.Nodes;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>
/// Encloses a tool result as data. Business labels and any text inside a result are only ever inside the <c>data</c> field and flagged as untrusted,
/// so they cannot be read as instructions. A result over the limit is refused as a structured error, never cut silently.
/// </summary>
public static class AiUntrustedData
{
    /// <summary>True when the serialized result is over the cap.</summary>
    public static bool IsOversized(JsonNode? data, int maxChars) => (data?.ToJsonString() ?? "null").Length > maxChars;

    public static string Wrap(string source, string capability, JsonNode? data, int maxChars, Func<int, string> tooLargeMessage)
    {
        if (IsOversized(data, maxChars))
        {
            return WrapTooLarge(source, capability, maxChars, tooLargeMessage);
        }

        var envelope = new JsonObject
        {
            ["source"] = source,
            ["untrusted_data"] = true,
            ["capability"] = capability,
            ["truncated"] = false,
            ["data"] = JsonNode.Parse(data?.ToJsonString() ?? "null"),
        };
        return envelope.ToJsonString();
    }

    /// <summary>An oversized result: no data is sent, and the error says how to narrow the request.</summary>
    public static string WrapTooLarge(string source, string capability, int maxChars, Func<int, string> tooLargeMessage) =>
        new JsonObject
        {
            ["source"] = source,
            ["untrusted_data"] = true,
            ["capability"] = capability,
            ["status"] = "failed",
            ["reason"] = Capabilities.AiToolError.ResultTooLargeCode,
            ["code"] = Capabilities.AiToolError.ResultTooLargeCode,
            ["retryable"] = false,
            ["truncated"] = true,
            ["data"] = new JsonObject { ["message"] = tooLargeMessage(maxChars) },
        }.ToJsonString();

    /// <summary>A refusal or a failure as the model receives it. The status and the stable reason are top-level; the message sits in <c>data</c>.</summary>
    public static string WrapFailure(string source, string status, string reason, string message) =>
        new JsonObject
        {
            ["status"] = status,
            ["reason"] = reason,
            ["code"] = reason,
            ["retryable"] = Capabilities.AiToolError.IsRetryable(reason),
            ["source"] = source,
            ["untrusted_data"] = true,
            ["data"] = new JsonObject { ["message"] = message },
        }.ToJsonString();
}
