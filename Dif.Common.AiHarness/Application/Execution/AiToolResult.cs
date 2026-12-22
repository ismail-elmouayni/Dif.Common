using Dif.Common.AiHarness.Domain.Actions;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// What the model receives for a tool call. <see cref="Status"/> is <c>completed</c>, <c>refused</c>, <c>failed</c> or <c>awaiting_confirmation</c>.
/// <see cref="ResultJson"/> is the untrusted-data envelope for a completed read, or a structured refusal. <see cref="Action"/> is the audit row.
/// </summary>
public sealed record AiToolResult(string Status, string ResultJson, AiActionRecord? Action);
