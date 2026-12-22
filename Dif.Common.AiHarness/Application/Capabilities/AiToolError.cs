using System.Globalization;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Texts;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// A structured tool error: a stable <see cref="Code"/>, the status the model receives and whether a retry of the same call can succeed. It never
/// widens a right and never claims that an action ran. The existing <c>reason</c> field is kept by the callers.
/// </summary>
public sealed record AiToolError(string Status, string Code, string Message)
{
    public const string InvalidArgumentsCode = "invalid_arguments";
    public const string MissingArgumentCode = "missing_argument";
    public const string ToolUnavailableCode = "tool_unavailable";
    public const string ResultTooLargeCode = "result_too_large";
    public const string InterruptedCode = "interrupted";
    public const string TimeoutCode = "timeout";

    public bool Retryable => IsRetryable(Code);

    public static AiToolError InvalidArguments(string message) => new("refused", InvalidArgumentsCode, message);

    public static AiToolError MissingArgument(string message) => new("refused", MissingArgumentCode, message);

    public static AiToolError ToolUnavailable(string message) => new("failed", ToolUnavailableCode, message);

    public static AiToolError ResultTooLarge(int maxChars) => new(
        "failed",
        ResultTooLargeCode,
        string.Format(CultureInfo.InvariantCulture, AiServerTexts.Get("Tool.ResultTooLarge"), maxChars));

    public static AiToolError Interrupted(string message) => new("failed", InterruptedCode, message);

    /// <summary>Only an unavailable tool, an interruption or a timeout may succeed on a plain retry; a refusal or an argument error never does.</summary>
    public static bool IsRetryable(string code) => code is ToolUnavailableCode or InterruptedCode or TimeoutCode;

    /// <summary>The refusal or failure as the model receives it: the stable reason is kept, plus the code and the retry flag.</summary>
    public JsonObject ToPayload(string reason) => new()
    {
        ["status"] = Status,
        ["reason"] = reason,
        ["code"] = Code,
        ["retryable"] = Retryable,
        ["message"] = Message,
    };
}
