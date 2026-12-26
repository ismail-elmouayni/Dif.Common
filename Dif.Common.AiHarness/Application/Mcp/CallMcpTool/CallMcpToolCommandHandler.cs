using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;
using FluentResults;
using Microsoft.Extensions.Logging;

namespace Dif.Common.AiHarness.Application.Mcp.CallMcpTool;

/// <summary>
/// Runs one external call through the common executor, with the identity of the token only. The member must still be an active member of the tenant,
/// and the tenant and the rights are established for this request before the executor runs. The order is the connection state (revoked or expired),
/// the rate limit, the executor, the translation of its outcome into the public result, the size bound, then one save. A refusal is never an
/// exception: it is a structured result.
/// </summary>
public sealed class CallMcpToolCommandHandler(
    IAiHostContext host,
    McpCallIdentity identity,
    IAiMembership membership,
    AiToolExecutor executor,
    AiCapabilityRegistry registry,
    McpToolRefusalFactory refusals,
    IMcpRateLimiter rateLimiter,
    IAiMcpConnectionStore connections,
    IAiAuditStore audit,
    AiMcpOptions options,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<CallMcpToolCommandHandler> logger,
    IAiMcpCallObserver observer) : ICommandHandler<CallMcpToolCommand, McpToolOutcome>
{
    private static readonly Action<ILogger, string, Guid, string, double, Exception?> _callLogged = LoggerMessage.Define<string, Guid, string, double>(
        LogLevel.Information,
        new EventId(1, "McpToolCall"),
        "MCP call {Capability} on connection {ConnectionId}: {Status} in {ElapsedMs} ms");

    private const string _modelId = "mcp-client";

    public async Task<Result<McpToolOutcome>> HandleAsync(CallMcpToolCommand command, CancellationToken cancellationToken)
    {
        var started = clock.GetTimestamp();
        Result<McpToolOutcome> result;
        try
        {
            result = await HandleCoreAsync(command, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A call that throws is measured as unexpected, and the exception is rethrown unchanged. A caller cancellation is not an outcome.
            Observe(command.ToolName, AiMcpCallOutcome.Unexpected);
            throw;
        }

        // Diagnostics without arguments, results or tokens: the tool name, the connection, the outcome and the duration only.
        _callLogged(logger, command.ToolName, identity.ConnectionId, result.IsSuccess && !result.Value.IsError ? "succeeded" : "refused", clock.GetElapsedTime(started).TotalMilliseconds, null);
        Observe(command.ToolName, result.IsSuccess ? OutcomeOf(result.Value) : AiMcpCallOutcome.Unexpected);
        return result;
    }

    /// <summary>The measurement of one call: the kind of the requested tool and the closed outcome. A failing observer never changes the call.</summary>
    private void Observe(string toolName, AiMcpCallOutcome outcome)
    {
        try
        {
            observer.CallCompleted(new AiMcpCallMeasurement(KindOf(toolName), outcome));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Telemetry is best effort: the call's outcome stands as it is.
        }
    }

    /// <summary>The registry effect level of the requested tool: read, any other level as write, an unknown tool as other.</summary>
    private AiMcpCallKind KindOf(string toolName)
    {
        if (!registry.TryGet(toolName, out var capability))
        {
            return AiMcpCallKind.Other;
        }

        return capability.Level == AiEffectLevel.Read ? AiMcpCallKind.Read : AiMcpCallKind.Write;
    }

    private static AiMcpCallOutcome OutcomeOf(McpToolOutcome outcome)
    {
        if (!outcome.IsError)
        {
            return AiMcpCallOutcome.Success;
        }

        return outcome.Refusal?.Code switch
        {
            McpRefusalCodes.ConfirmationRequired => AiMcpCallOutcome.Success,
            McpRefusalCodes.InvalidArguments or McpRefusalCodes.ResultTooLarge => AiMcpCallOutcome.Validation,
            McpRefusalCodes.UnknownCapability => AiMcpCallOutcome.NotFound,
            McpRefusalCodes.TenantAccessLost or McpRefusalCodes.ConnectionRevoked or McpRefusalCodes.RateLimited
                or McpRefusalCodes.PolicyDenied or McpRefusalCodes.MemberRightMissing
                or McpRefusalCodes.AssistantSuspended or McpRefusalCodes.AssistantDisabled => AiMcpCallOutcome.Forbidden,
            _ => AiMcpCallOutcome.Unexpected,
        };
    }

    private async Task<Result<McpToolOutcome>> HandleCoreAsync(CallMcpToolCommand command, CancellationToken cancellationToken)
    {
        identity.EnsureEstablished();
        if (await membership.FindActiveMemberRightsAsync(identity.IdentitySubject, identity.TenantId, cancellationToken) is null
            || !await host.EstablishTenantAsync(identity.TenantId, cancellationToken))
        {
            // The member no longer holds the tenant: a structured refusal, audited with the connection's tenant. Nothing runs.
            audit.Record(
                identity.TenantId,
                options.TenantAccessLostAuditAction,
                "AiMcpConnection",
                identity.ConnectionId.ToString(),
                JsonSerializer.Serialize(new { tool = command.ToolName, client = identity.ClientName, decision = "refused" }, AiJson.Options));
            return Result.Ok(McpToolOutcome.Refused(refusals.Create(McpRefusalCodes.TenantAccessLost, command.ToolName, null, null, identity.TenantId)));
        }

        var now = clock.GetUtcNow();
        var invocation = new AiToolInvocation(
            identity.UserId,
            identity.ConnectionId,
            AiProviderId.ExternalMcp,
            _modelId,
            Guid.NewGuid().ToString("N"),
            command.ToolName,
            command.ArgumentsJson,
            CallsBeforeThisOne: 0,
            identity.ClientName);

        var connection = await connections.FindAsync(identity.ConnectionId, cancellationToken);
        AiToolResult result;
        McpToolOutcome outcome;

        // A revoked or expired connection is answered before the limiter: its answer never depends on the call budget.
        var stateReason = ConnectionStateReason(connection, now);
        if (stateReason is not null)
        {
            result = await executor.RefuseAsync(invocation, stateReason, "The MCP connection is revoked or expired.");
            outcome = McpToolOutcome.Refused(Refusal(stateReason, result, identity.TenantId));
        }
        else
        {
            var retryAfter = rateLimiter.TryAcquire(identity.ConnectionId, identity.UserId);
            if (retryAfter is { } delay)
            {
                result = await executor.RefuseAsync(invocation, McpRefusalCodes.RateLimited, "The call limit of this connection is reached.");
                outcome = McpToolOutcome.Refused(Refusal(McpRefusalCodes.RateLimited, result, identity.TenantId, retryAfterSeconds: (int)Math.Ceiling(delay.TotalSeconds)));
            }
            else
            {
                result = await executor.ExecuteAsync(invocation, cancellationToken);
                outcome = Translate(result);
            }
        }

        if (connection is not null)
        {
            await connections.RecordUseAsync(connection, now, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Ok(outcome);
    }

    /// <summary>
    /// The refusal reason of a connection that no longer grants calls: a revocation by member removal is a lost tenant access, any other revocation or
    /// an expiry is a connection refusal. Null for an active connection, and for an unknown one (the executor refuses it).
    /// </summary>
    private static string? ConnectionStateReason(AiMcpConnection? connection, DateTimeOffset now)
    {
        if (connection is null)
        {
            return null;
        }

        if (connection.RevokedAt is not null)
        {
            return connection.RevokedReason == AiMcpRevocationReason.MemberRemoved ? McpRefusalCodes.TenantAccessLost : McpRefusalCodes.ConnectionRevoked;
        }

        return connection.IsActive(now) ? null : "connection_expired";
    }

    private McpToolOutcome Translate(AiToolResult result)
    {
        switch (result.Status)
        {
            case AiNames.ToolStatuses.Completed:
                return Encoding.UTF8.GetByteCount(result.ResultJson) > options.Limits.MaxResultBytes
                    ? McpToolOutcome.Refused(Refusal(McpRefusalCodes.ResultTooLarge, result, identity.TenantId))
                    : McpToolOutcome.Success(result.ResultJson) with { Images = result.Images };
            case AiNames.ToolStatuses.AwaitingConfirmation:
                return McpToolOutcome.Refused(Refusal("awaiting_confirmation", result, identity.TenantId, pendingActionId: result.Action?.Id));
            case AiNames.ToolStatuses.Refused:
                var reason = result.Action?.ReasonCode ?? "forbidden";
                var argumentErrors = reason == AiToolError.InvalidArgumentsCode ? MessageOf(result.ResultJson) : null;
                return McpToolOutcome.Refused(Refusal(reason, result, identity.TenantId, argumentErrors: argumentErrors));
            default:
                return McpToolOutcome.Failure(result.ResultJson);
        }
    }

    private McpToolRefusal Refusal(
        string reason,
        AiToolResult result,
        Guid tenantId,
        Guid? pendingActionId = null,
        int? retryAfterSeconds = null,
        string? argumentErrors = null)
    {
        var capabilityName = result.Action?.Capability ?? McpRefusalCodes.UnknownCapability;
        var known = registry.TryGet(capabilityName, out var capability);
        return refusals.Create(
            reason,
            capabilityName,
            known ? capability!.Family : null,
            known ? capability!.Level : null,
            tenantId,
            pendingActionId,
            retryAfterSeconds,
            argumentErrors);
    }

    /// <summary>The harness-written message of a refusal payload, or null when the payload has none.</summary>
    private static string? MessageOf(string resultJson)
    {
        try
        {
            return JsonNode.Parse(resultJson)?["message"]?.GetValue<string>();
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
