using System.Globalization;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The wire state of the harness mapped to text keys (<see cref="AiTexts"/>) and tones. Pure functions: no state, no call, so each mapping is
/// tested on its own. The keys are resolved by the ViewModels through <see cref="IAiTexts"/>, so a host text replaces any of them.
/// </summary>
public static class AiStatePresentation
{
    /// <summary>The provider card state: connection status first, then the compatibility of the selected model.</summary>
    public static (string Key, AiTone Tone) ProviderState(string? status, string? selectedCompatibility) => status switch
    {
        null => ("provider.state.notConfigured", AiTone.Muted),
        AiNames.ConnectionStatuses.Revoked => ("provider.state.revoked", AiTone.Danger),
        AiNames.ConnectionStatuses.ModelUnavailable => ("provider.state.modelUnavailable", AiTone.Warning),
        AiNames.ConnectionStatuses.ProviderError => ("provider.state.providerError", AiTone.Danger),
        AiNames.ConnectionStatuses.Connecting => ("provider.state.connecting", AiTone.Info),
        AiNames.ConnectionStatuses.Connected when selectedCompatibility != AiNames.Compatibilities.Incompatible => ("provider.state.connected", AiTone.Success),
        _ => selectedCompatibility switch
        {
            AiNames.Compatibilities.Compatible => ("provider.state.connected", AiTone.Success),
            AiNames.Compatibilities.Incompatible => ("provider.state.modelIncompatible", AiTone.Danger),
            _ => ("provider.state.modelToTest", AiTone.Warning),
        },
    };

    /// <summary>The place of a model in the list: compatible first, then not tested, then incompatible.</summary>
    public static int CompatibilityRank(string compatibility) => compatibility switch
    {
        AiNames.Compatibilities.Compatible => 0,
        AiNames.Compatibilities.NotTested => 1,
        _ => 2,
    };

    public static string CompatibilityKey(string compatibility) => compatibility switch
    {
        AiNames.Compatibilities.Compatible => "provider.compat.compatible",
        AiNames.Compatibilities.Incompatible => "provider.compat.incompatible",
        _ => "provider.compat.notTested",
    };

    /// <summary>The tone of a model in the list: an untested model asks for a check, an incompatible one is simply off.</summary>
    public static AiTone CompatibilityTone(string compatibility) => compatibility switch
    {
        AiNames.Compatibilities.Compatible => AiTone.Success,
        AiNames.Compatibilities.NotTested => AiTone.Warning,
        _ => AiTone.Muted,
    };

    /// <summary>The verdict of a test as the result line reads it.</summary>
    public static string TestVerdictKey(string? compatibility) => compatibility switch
    {
        AiNames.Compatibilities.Compatible => "provider.test.verdict.compatible",
        AiNames.Compatibilities.Incompatible => "provider.test.verdict.incompatible",
        _ => "provider.test.verdict.notRun",
    };

    /// <summary>The text of an action status (<see cref="AiNames.ActionStatuses"/>), or null for an unknown status.</summary>
    public static string? ActionStatusKey(string status) => status switch
    {
        AiNames.ActionStatuses.Proposed => "confirm.status.proposed",
        AiNames.ActionStatuses.AwaitingConfirmation => "confirm.status.awaitingConfirmation",
        AiNames.ActionStatuses.Refused => "confirm.status.refused",
        AiNames.ActionStatuses.Running => "confirm.status.running",
        AiNames.ActionStatuses.Succeeded => "confirm.status.succeeded",
        AiNames.ActionStatuses.Failed => "confirm.status.failed",
        AiNames.ActionStatuses.NeedsVerification => "confirm.status.needsVerification",
        _ => null,
    };

    public static AiTone ActionTone(string status) => status switch
    {
        AiNames.ActionStatuses.Succeeded => AiTone.Success,
        AiNames.ActionStatuses.Failed or AiNames.ActionStatuses.Refused => AiTone.Danger,
        AiNames.ActionStatuses.NeedsVerification => AiTone.Warning,
        AiNames.ActionStatuses.AwaitingConfirmation or AiNames.ActionStatuses.Running => AiTone.Info,
        _ => AiTone.Muted,
    };

    /// <summary>The status of an action in one or two words, as the log reads it, or null for an unknown status.</summary>
    public static string? ActionLogStatusKey(string status) =>
        ActionStatusKey(status) is null ? null : CamelKey("action.status", status);

    /// <summary>The tone of an action in the log: one that still waits for a person stands out.</summary>
    public static AiTone ActionLogTone(string status) =>
        status == AiNames.ActionStatuses.AwaitingConfirmation ? AiTone.Warning : ActionTone(status);

    /// <summary>The text of a MCP connection state. An unknown state is shown as the unknown text, never as the raw wire value.</summary>
    public static string McpStateKey(string state) => state switch
    {
        AiNames.McpConnectionStates.Connected => "mcp.state.connected",
        AiNames.McpConnectionStates.Revoked => "mcp.state.revoked",
        AiNames.McpConnectionStates.Expired => "mcp.state.expired",
        AiNames.McpConnectionStates.AssistantSuspended => "mcp.state.assistantSuspended",
        AiNames.McpConnectionStates.AssistantDisabled => "mcp.state.assistantDisabled",
        AiNames.McpConnectionStates.McpNotAllowed => "mcp.state.notAllowed",
        _ => "mcp.state.unknown",
    };

    public static AiTone McpStateTone(string state) => state switch
    {
        AiNames.McpConnectionStates.Connected => AiTone.Success,
        AiNames.McpConnectionStates.AssistantSuspended
            or AiNames.McpConnectionStates.AssistantDisabled
            or AiNames.McpConnectionStates.McpNotAllowed => AiTone.Warning,
        _ => AiTone.Muted,
    };

    /// <summary>A connection that still works or could still work can be revoked; a revoked or expired one cannot.</summary>
    public static bool McpCanRevoke(string state) => state is not (AiNames.McpConnectionStates.Revoked or AiNames.McpConnectionStates.Expired);

    /// <summary>The rights of a connection in short: read, or read and write.</summary>
    public static string McpAccessKey(IReadOnlyList<string> scopes) =>
        scopes.Contains(AiNames.McpScopes.Write) ? "mcp.access.readWrite" : "mcp.access.read";

    public static string McpModeKey(string accessMode) =>
        accessMode == AiNames.AccessModes.Mcp ? "mcp.mode.mcp" : "mcp.mode.apiKey";

    /// <summary>The text of a local readiness state (the same states as the server's local status).</summary>
    public static string LocalStateKey(string? state) => state switch
    {
        AiNames.LocalStates.Ready => "local.state.ready",
        AiNames.LocalStates.Loading => "local.state.loading",
        AiNames.LocalStates.ModelMissing => "local.state.modelMissing",
        AiNames.LocalStates.Incompatible => "local.state.incompatible",
        AiNames.LocalStates.InsufficientResources => "local.state.insufficientResources",
        AiNames.LocalStates.Busy => "local.state.busy",
        AiNames.LocalStates.InferenceError => "local.state.inferenceError",
        _ => "local.state.unknown",
    };

    /// <summary>The short label of a local state, for the header and the state pill.</summary>
    public static string LocalStateLabelKey(string? state) => state switch
    {
        AiNames.LocalStates.Ready => "local.label.ready",
        AiNames.LocalStates.Loading => "local.label.loading",
        AiNames.LocalStates.ModelMissing => "local.label.modelMissing",
        AiNames.LocalStates.Incompatible => "local.label.incompatible",
        AiNames.LocalStates.InsufficientResources => "local.label.insufficientResources",
        AiNames.LocalStates.Busy => "local.label.busy",
        AiNames.LocalStates.InferenceError => "local.label.inferenceError",
        _ => "local.label.unknown",
    };

    public static AiTone LocalStateTone(string? state) => state switch
    {
        AiNames.LocalStates.Ready => AiTone.Success,
        AiNames.LocalStates.Loading or AiNames.LocalStates.Busy => AiTone.Info,
        AiNames.LocalStates.ModelMissing or AiNames.LocalStates.InsufficientResources => AiTone.Warning,
        _ => AiTone.Danger,
    };

    /// <summary>A state that says what went wrong is an error (assertive); loading, busy and ready are information (polite).</summary>
    public static AiNoticeSeverity LocalStateSeverity(string? state) => state switch
    {
        AiNames.LocalStates.ModelMissing or AiNames.LocalStates.Incompatible or AiNames.LocalStates.InsufficientResources
            or AiNames.LocalStates.InferenceError or null => AiNoticeSeverity.Error,
        _ => AiNoticeSeverity.Info,
    };

    /// <summary>The text of a turn state the panel shows; null when the turn completed normally.</summary>
    public static string? TurnStateKey(string turnState) => turnState switch
    {
        AiNames.TurnStates.LimitReached => "chat.turn.limitReached",
        AiNames.TurnStates.Stopped => "chat.turn.stopped",
        AiNames.TurnStates.ProviderError => "chat.turn.providerError",
        AiNames.TurnStates.AwaitingConfirmation => "chat.turn.awaitingConfirmation",
        AiNames.TurnStates.Disabled => "chat.turn.disabled",
        AiNames.TurnStates.Busy => "local.state.busy",
        _ => null,
    };

    /// <summary>The label of a message kind above the message.</summary>
    public static string MessageKindKey(string kind) => kind switch
    {
        AiNames.MessageKinds.User => "message.kind.user",
        AiNames.MessageKinds.Assistant => "message.kind.assistant",
        AiNames.MessageKinds.ToolCall => "message.kind.toolCall",
        AiNames.MessageKinds.ToolResult => "message.kind.toolResult",
        AiNames.MessageKinds.Confirmation => "message.kind.confirmation",
        AiNames.MessageKinds.Proposal => "message.kind.proposal",
        _ => "message.kind.notice",
    };

    public static string SeverityKey(string? severity) =>
        severity == AiNames.Severities.Warning ? "finding.severity.warning" : "finding.severity.info";

    public static string FindingSourceKey(string? source) =>
        source == AiNames.FindingSources.Ai ? "finding.source.ai" : "finding.source.server";

    /// <summary>The label of a policy level (the wire name, lower-cased after the <c>level.</c> prefix).</summary>
    public static string LevelKey(string level) => CamelKey("level", level);

    /// <summary>The label of a policy decision.</summary>
    public static string DecisionKey(string decision) => CamelKey("decision", decision);

    /// <summary>
    /// A date and time as a member reads it: today or yesterday with the time, else the date, with the time when <paramref name="timeWhenOlder"/>
    /// is true. The day is the one of the clock's time zone.
    /// </summary>
    public static string RelativeDateTime(IAiTexts texts, DateTimeOffset value, TimeProvider clock, bool timeWhenOlder)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(clock);
        var local = TimeZoneInfo.ConvertTime(value, clock.LocalTimeZone);
        var time = local.ToString("HH:mm", CultureInfo.InvariantCulture);
        var days = (clock.GetLocalNow().Date - local.Date).Days;
        var date = local.ToString("d", CultureInfo.CurrentUICulture);
        return days switch
        {
            0 => texts.Format("common.today", time),
            1 => texts.Format("common.yesterday", time),
            _ => timeWhenOlder ? texts.Format("common.onDateTime", date, time) : texts.Format("common.onDate", date),
        };
    }

    private static string CamelKey(string prefix, string value) =>
        string.IsNullOrEmpty(value) ? prefix : $"{prefix}.{char.ToLowerInvariant(value[0])}{value[1..]}";
}
