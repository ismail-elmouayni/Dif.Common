using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Pipeline;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// The single path by which the assistant touches the application: chat and external MCP calls both come here. Every call is checked in a fixed
/// order and fails closed: tenant established and not impersonated, conversation and connection of the user, tenant policy, the member's own right
/// (minimum of both), the turn limits, the arguments against the schema, then the decision. Each call leaves an <see cref="AiActionRecord"/> and an
/// audit row, including the refused ones. A wrapped command that fails or throws has its unsaved changes detached, so the turn's save never persists
/// them. The caller saves the unit of work.
/// </summary>
public sealed partial class AiToolExecutor(
    IAiHostContext host,
    AiCapabilityRegistry registry,
    AiProviderCatalog providers,
    IAiConnectionStore connections,
    IAiPolicyStore policies,
    IAiConversationStore conversations,
    IAiActionStore actions,
    IAiAuditStore audit,
    IMediator mediator,
    IAiChangeScrubber scrubber,
    IAiReviewer reviewer,
    AiPolicyRuleSet ruleSet,
    AiLimitsOptions limits,
    TimeProvider clock,
    IAiMcpConnectionStore? mcpConnections = null,
    AiMcpOptions? mcpOptions = null,
    AiUntrustedDataSource? untrustedSource = null)
{
    private string untrustedDataSource => untrustedSource?.Value ?? AiUntrustedDataSource.DefaultValue;

    /// <summary>The audit action of a call to a name that is not registered. A constant, so model text never reaches the audit action column.</summary>
    public const string UnknownCapabilityAuditAction = "ai.unknown_capability";

    /// <summary>The audit action of an external call replayed while its confirmation is still pending.</summary>
    public const string ReplayAuditAction = "ai.mcp_replay";

    /// <summary>The argument of a tool call that carries the model's own findings for a review. It is not a business argument.</summary>
    public const string ModelFindingsArgument = "findings";

    private const int _summaryMaxLength = 200;
    private const int _capabilityNameMaxLength = 64;

    /// <summary>Runs one tool call of the caller and returns the result the model receives.</summary>
    public async Task<AiToolResult> ExecuteAsync(AiToolInvocation invocation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        var tenant = EstablishedTenant();
        if (tenant is null)
        {
            return new AiToolResult("refused", Json(new { status = "refused", reason = AiRefusalReasons.TenantNotEstablished, message = "No tenant is established for this request." }), null);
        }

        var now = clock.GetUtcNow();
        var known = registry.TryGet(invocation.CapabilityName, out var capability);
        var confirmationCapable = known && capability!.Level is AiEffectLevel.Validate or AiEffectLevel.Transmit;
        var arguments = ParseArguments(invocation.ArgumentsJson);

        // The model findings are not a business argument: they leave the arguments before canonicalization, so the hash and the replay do not change.
        JsonNode? modelFindings = null;
        int? modelFindingsBytes = null;
        if (confirmationCapable && arguments is JsonObject argumentObject && argumentObject.Remove(ModelFindingsArgument, out var found))
        {
            // The whole invocation is bounded by the argument limit too: a report that rides on an oversized invocation is dropped, not the call (spec 37, AC-2.b).
            modelFindings = found;
            modelFindingsBytes = Encoding.UTF8.GetByteCount(invocation.ArgumentsJson) > limits.MaxArgumentBytes
                ? int.MaxValue
                : RawMemberBytes(invocation.ArgumentsJson, ModelFindingsArgument);
        }

        var canonicalArguments = AiCanonicalJson.Canonicalize(arguments);
        var verdict = known
            ? await EvaluateAsync(invocation.UserId, tenant.Value, invocation.ConversationId, invocation.Provider, capability!, cancellationToken)
            : new AiAccessVerdict(AiPolicyDecision.Forbidden, AiRefusalReasons.UnknownCapability, null);
        if (known && capability!.RequiresWebSearch
            && (verdict.Decision == AiPolicyDecision.RequireConfirmation || (verdict.Decision == AiPolicyDecision.Allowed && invocation.WebSearch is null)))
        {
            // The search belongs to a chat turn whose provider can search: it cannot run elsewhere, nor later from a confirmation.
            verdict = Forbidden(AiRefusalReasons.ToolUnavailable);
        }

        var decision = verdict.Decision;
        if (known && capability!.Level is AiEffectLevel.Validate or AiEffectLevel.Transmit && decision == AiPolicyDecision.Allowed)
        {
            decision = AiPolicyDecision.RequireConfirmation;
        }

        // A replayed external call reuses the action still awaiting confirmation, so it never creates a second pending write or transmission.
        if (known && decision == AiPolicyDecision.RequireConfirmation && providers.AuthModeOf(invocation.Provider) == AiProviderAuthMode.ExternalClient)
        {
            var replay = await ReplayOfPendingAsync(invocation, tenant.Value, capability!, canonicalArguments, decision, now, cancellationToken);
            if (replay is not null)
            {
                return replay;
            }
        }

        var action = AiActionRecord.Propose(
            Guid.NewGuid(),
            invocation.ConversationId,
            invocation.UserId,
            tenant.Value,
            invocation.Provider,
            invocation.ModelId,
            known ? capability!.Name : "unknown_capability",
            known ? capability!.Level : AiEffectLevel.Read,
            canonicalArguments,
            known ? Summarize(arguments) : UnknownSummary(invocation.CapabilityName, arguments),
            AiContentHash.Sha256Hex(canonicalArguments),
            decision,
            Guid.NewGuid(),
            now,
            invocation.DeclaredClientName);
        actions.Add(action);

        if (decision == AiPolicyDecision.Forbidden)
        {
            return Refuse(action, verdict.ReasonCode ?? AiRefusalReasons.Forbidden, "The action is not allowed by the policy or by your rights.");
        }

        // The external channel validates, pages and caps its results with its own profile (its options); chat keeps the declared schema and the limits.
        var external = providers.AuthModeOf(invocation.Provider) == AiProviderAuthMode.ExternalClient;
        var mcpLimits = (mcpOptions ?? new AiMcpOptions()).Limits;
        var paging = external ? AiPagingProfile.ExternalMcp(mcpLimits) : null;
        var resultMaxChars = external ? mcpLimits.ToolResultMaxChars : limits.ToolResultMaxChars;
        var schema = known ? paging?.AdaptSchema(capability!.InputSchema) ?? capability!.InputSchema : null;
        var violation = await CheckLimitsAsync(invocation, verdict, schema, arguments, canonicalArguments, cancellationToken);
        if (violation is null && known && !confirmationCapable && arguments is JsonObject unexpected && unexpected.ContainsKey(ModelFindingsArgument))
        {
            // The findings exist only for the capabilities that ask a human to confirm.
            violation = (AiRefusalReasons.InvalidArguments, $"{ModelFindingsArgument} is not an argument of this capability.", null);
        }

        if (violation is not null)
        {
            return Refuse(action, violation.Value.Reason, violation.Value.Message, violation.Value.Code);
        }

        var call = new AiCapabilityCall(
            tenant.Value,
            arguments ?? new JsonObject(),
            mediator,
            AttestAccuracy: false,
            Since: null,
            Now: now,
            cancellationToken,
            Paging: paging)
        {
            WebSearch = invocation.WebSearch,
        };

        return decision == AiPolicyDecision.RequireConfirmation
            ? await RequestConfirmationAsync(action, capability!, call, now, modelFindings, modelFindingsBytes)
            : await ExecuteAllowedAsync(action, capability!, call, now, resultMaxChars);
    }

    /// <summary>
    /// Runs a registered capability and detaches the unsaved changes it leaves behind when it fails or throws. Used by the chat turn and by the human
    /// confirmation, so that neither saves a half-done command.
    /// </summary>
    public async Task<Result<object>> RunCapabilityAsync(AiCapability capability, AiCapabilityCall call)
    {
        ArgumentNullException.ThrowIfNull(capability);
        try
        {
            var result = await capability.ExecuteAsync(call);
            if (result.IsFailed)
            {
                scrubber.DetachNonAiEntries();
            }

            return result;
        }
        catch (Exception)
        {
            scrubber.DetachNonAiEntries();
            throw;
        }
    }

    /// <summary>Re-runs the access checks for a pending or uncertain action, when the human decides or rechecks it. Nothing is written.</summary>
    public async Task<AiAccessVerdict> RecheckAccessAsync(AiActionRecord action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        var tenant = EstablishedTenant();
        if (tenant != action.TenantId)
        {
            return new AiAccessVerdict(AiPolicyDecision.Forbidden, AiRefusalReasons.TenantMismatch, null);
        }

        if (!registry.TryGet(action.Capability, out var capability))
        {
            return new AiAccessVerdict(AiPolicyDecision.Forbidden, AiRefusalReasons.UnknownCapability, null);
        }

        return await EvaluateAsync(action.UserId, action.TenantId, action.ConversationId, action.Provider, capability, cancellationToken);
    }

    /// <summary>
    /// Refuses a call before any policy evaluation, with a stable reason and an audit row: the MCP server uses it for a tool that was not listed to this
    /// turn. Nothing is executed.
    /// </summary>
    public Task<AiToolResult> RefuseAsync(AiToolInvocation invocation, string reason, string message) =>
        RefuseAsync(invocation, reason, message, code: null);

    /// <summary>Writes the audit row of an action: the detailed record already holds the decision; this adds the audit trail entry.</summary>
    public void Audit(AiActionRecord action)
    {
        var details = Json(new
        {
            decision = action.PolicyDecision.ToString(),
            status = action.Status.ToString(),
            reason = action.ReasonCode,
        });
        var auditAction = registry.TryGet(action.Capability, out _) ? $"ai.{action.Capability}" : UnknownCapabilityAuditAction;
        audit.Record(action.TenantId, auditAction, "AiAction", action.Id.ToString(), details);
    }

    private Guid? EstablishedTenant() => host.TenantId;

    /// <summary>The UTF-8 size of one member as the model wrote it (whitespace included). Unreadable arguments count as oversized.</summary>
    private static int RawMemberBytes(string argumentsJson, string name)
    {
        try
        {
            using var document = JsonDocument.Parse(argumentsJson);
            return document.RootElement.TryGetProperty(name, out var member)
                ? Encoding.UTF8.GetByteCount(member.GetRawText())
                : 0;
        }
        catch (JsonException)
        {
            return int.MaxValue;
        }
    }
}
