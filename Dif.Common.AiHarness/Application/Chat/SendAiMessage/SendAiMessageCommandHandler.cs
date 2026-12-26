using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Chat.SendAiMessage;

/// <summary>
/// Runs one turn (see the partial files for the steps and the platform-managed branch). Limits: the tool calls of the turn, the turn deadline and the
/// monthly budget. Stops: the in-process cancellation and the persisted stop instant, both checked between steps. A provider failure ends the turn
/// with its own message and never switches provider. Each step is saved when it completes, so an executed action is never lost by a later failure.
/// A keyed provider uses its personal connection and the direct tool session. A platform-managed provider needs no connection, waits for a slot of
/// the platform gate before the clock starts, uses its own tool session, and leaves one diagnostics row per turn.
/// </summary>
public sealed partial class SendAiMessageCommandHandler(
    IAiHostContext host,
    IAiConversationStore conversations,
    IAiConnectionStore connections,
    IAiPolicyStore policies,
    IAiTenantDirectory tenants,
    AiProviderCatalog providers,
    IAiSecretProtector protector,
    IEnumerable<IAiProviderAdapter> adapters,
    AiToolExecutor executor,
    AiCapabilityRegistry registry,
    AiTurnRegistry turns,
    AiPolicyRuleSet ruleSet,
    AiLimitsOptions limits,
    AiPromptOptions prompt,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    IAiAuditStore? audit = null,
    LocalAiModelOptions? local = null,
    AiTurnGate? gate = null,
    ILocalAiStatusProvider? localStatus = null,
    IEnumerable<IAiToolSessionFactory>? sessionFactories = null) : ICommandHandler<SendAiMessageCommand, AiTurnResponse>
{
    private readonly AiTokenBudget _budget = new(connections, clock);
    private readonly LocalAiModelOptions _local = local ?? new LocalAiModelOptions();
    private readonly AiTurnGate _gate = gate ?? new AiTurnGate(
        (local ?? new LocalAiModelOptions()).MaxConcurrentTurns,
        (local ?? new LocalAiModelOptions()).QueueMax,
        TimeSpan.FromSeconds((local ?? new LocalAiModelOptions()).QueueTimeoutSeconds));

    public async Task<Result<AiTurnResponse>> HandleAsync(SendAiMessageCommand command, CancellationToken cancellationToken)
    {
        if (host.TenantId != command.TenantId)
        {
            return Result.Fail<AiTurnResponse>(AiChatFailures.TenantNotFound(command.TenantId));
        }

        var rights = await host.GetRightsAsync(cancellationToken);
        if (rights.IsImpersonating)
        {
            return Result.Fail<AiTurnResponse>(AiChatFailures.Conflict(AiChatNotices.ImpersonationRefused));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var conversation = await conversations.FindAsync(command.ConversationId, userId, command.TenantId, cancellationToken);
        if (conversation is null)
        {
            return Result.Fail<AiTurnResponse>(AiChatFailures.ConversationNotFound(command.ConversationId));
        }

        var now = clock.GetUtcNow();
        if (conversation.IsExpired(now))
        {
            return Result.Fail<AiTurnResponse>(AiChatFailures.Conflict(AiChatNotices.Expired));
        }

        var text = command.Text?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return Result.Fail<AiTurnResponse>(AiChatFailures.Invalid(AiChatNotices.EmptyMessage, nameof(command.Text)));
        }

        if (text.Length > AiConversation.MaxUserMessageLength)
        {
            return Result.Fail<AiTurnResponse>(AiChatFailures.Invalid(AiChatNotices.MessageTooLong, nameof(command.Text)));
        }

        var policy = await policies.FindAsync(command.TenantId, cancellationToken) ?? TenantAiPolicy.Create(command.TenantId);
        if (!providers.TryGet(conversation.Provider, out var descriptor))
        {
            return await EndWithNoticeAsync(conversation, text, AiNames.TurnStates.ProviderError, AiChatNotices.ProviderUnavailable, now, cancellationToken);
        }

        if (descriptor.AuthMode == AiProviderAuthMode.PlatformManaged)
        {
            if (PlatformBlocked(policy, conversation) is { } platformBlock)
            {
                return await EndWithNoticeAsync(conversation, text, platformBlock.State, platformBlock.Notice, now, cancellationToken);
            }

            return await RunTurnAsync(conversation, userId, policy, null, text, rights, descriptor.AuthMode, cancellationToken);
        }

        var connection = await connections.FindAsync(userId, conversation.Provider, cancellationToken);
        var usage = await connections.FindUsageAsync(userId, AiTokenUsage.MonthOf(now), cancellationToken);
        if (Blocked(policy, conversation.Provider, connection, usage) is { } block)
        {
            return await EndWithNoticeAsync(conversation, text, block.State, block.Notice, now, cancellationToken);
        }

        return await RunTurnAsync(conversation, userId, policy, connection!, text, rights, descriptor.AuthMode, cancellationToken);
    }

    private async Task<Result<AiTurnResponse>> RunTurnAsync(
        AiConversation conversation,
        Guid userId,
        TenantAiPolicy policy,
        AiProviderConnection? connection,
        string text,
        AiMemberRights rights,
        AiProviderAuthMode authMode,
        CancellationToken cancellationToken)
    {
        using var turn = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (!turns.TryStart(conversation.Id, turn))
        {
            return Result.Fail<AiTurnResponse>(AiChatFailures.Conflict(AiChatNotices.NoRunningTurn));
        }

        var platform = authMode == AiProviderAuthMode.PlatformManaged;
        AiTurnLease? lease = null;
        try
        {
            if (platform)
            {
                // The status is read only while no slot is held. While another turn runs, the probe answers busy: that is a reason to queue, not to refuse.
                if (!_gate.IsBusy && await PreflightAsync(turn.Token) is { } notReady)
                {
                    return await EndWithNoticeAsync(conversation, text, notReady.State, notReady.Notice, clock.GetUtcNow(), cancellationToken);
                }

                try
                {
                    lease = await _gate.TryAcquireAsync(turn.Token);
                }
                catch (OperationCanceledException) when (turn.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                {
                    return await EndWithNoticeAsync(conversation, text, AiNames.TurnStates.Stopped, AiChatNotices.Stopped, clock.GetUtcNow(), cancellationToken);
                }

                if (lease is null)
                {
                    return await EndWithNoticeAsync(conversation, text, AiNames.TurnStates.Busy, AiChatNotices.Busy, clock.GetUtcNow(), cancellationToken);
                }
            }

            var factory = FactoryFor(conversation.Provider, authMode);
            if (factory is null)
            {
                return await EndWithNoticeAsync(conversation, text, AiNames.TurnStates.ProviderError, AiChatNotices.ToolsUnavailable, clock.GetUtcNow(), cancellationToken);
            }

            turn.CancelAfter(TimeSpan.FromSeconds(limits.TurnTimeoutSeconds));
            var startedAt = clock.GetUtcNow();
            var appended = new List<AiMessage>();
            conversation.ClearStop();
            Track(appended, conversation.Append(Guid.NewGuid(), AiMessageKind.User, text, startedAt));
            await unitOfWork.SaveChangesAsync(CancellationToken.None);

            var context = new AiTurnContext(
                userId,
                conversation.TenantId,
                conversation.Id,
                conversation.Provider,
                conversation.ModelId,
                startedAt.AddSeconds(limits.TurnTimeoutSeconds),
                policy)
            {
                WebSearch = AiTurnWebSearch.For(AiProviderAdapters.Find(adapters, conversation.Provider), conversation.ModelId, limits),
            };
            var progress = new TurnProgress();
            var trace = new AiToolSessionTrace();
            IAiToolSession? session = null;
            TurnOutcome outcome;
            try
            {
                // Opening and listing can fail or be stopped: each ends the turn with its own state and is still audited.
                session = await factory.OpenAsync(context, turn.Token);
                trace = session.Trace;
                outcome = await RunStepsAsync(conversation, userId, policy, connection, session, context.WebSearch, rights, authMode, appended, turn, progress, cancellationToken);
            }
            catch (AiToolSessionException)
            {
                outcome = new TurnOutcome(AiNames.TurnStates.ProviderError, AiChatNotices.ToolsUnavailable);
            }
            catch (OperationCanceledException) when (turn.IsCancellationRequested)
            {
                outcome = await StoppedOrTimedOutAsync(conversation, userId, cancellationToken);
            }
            finally
            {
                if (session is not null)
                {
                    await session.DisposeAsync();
                }
            }

            if (session is not null && !session.IsQuiescent)
            {
                // The server still executes a call on this turn's scoped state: nothing is persisted through it while it runs.
                return Result.Fail<AiTurnResponse>(AiChatFailures.Conflict(AiChatNotices.UnfinishedTurn));
            }

            if (outcome.Notice is { } notice)
            {
                Track(appended, conversation.Append(Guid.NewGuid(), AiMessageKind.Notice, notice, clock.GetUtcNow()));
            }

            if (platform)
            {
                RecordTurnDiagnostics(conversation, outcome, trace, progress.Steps, lease?.QueueWait ?? TimeSpan.Zero, startedAt);
            }

            await unitOfWork.SaveChangesAsync(CancellationToken.None);
            return Result.Ok(new AiTurnResponse(appended.Select(AiChatMapping.ToResponse).ToList(), outcome.TurnState, outcome.Notice));
        }
        finally
        {
            lease?.Dispose();
            turns.Finish(conversation.Id);
        }
    }

    /// <summary>Ends a turn that could not start: the user message and a notice are stored, and no model is called.</summary>
    private async Task<Result<AiTurnResponse>> EndWithNoticeAsync(
        AiConversation conversation,
        string text,
        string state,
        string notice,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var appended = new List<AiMessage>();
        Track(appended, conversation.Append(Guid.NewGuid(), AiMessageKind.User, text, now));
        Track(appended, conversation.Append(Guid.NewGuid(), AiMessageKind.Notice, notice, now));
        await unitOfWork.SaveChangesAsync(CancellationToken.None);
        return Result.Ok(new AiTurnResponse(appended.Select(AiChatMapping.ToResponse).ToList(), state, notice));
    }

    /// <summary>The state that ends the turn before any model call: disabled, suspended, provider not allowed, connection unusable or budget spent.</summary>
    private static (string State, string Notice)? Blocked(TenantAiPolicy policy, AiProviderId provider, AiProviderConnection? connection, AiTokenUsage? usage)
    {
        if (!policy.IsOperational)
        {
            return (AiNames.TurnStates.Disabled, AiChatNotices.Disabled);
        }

        if (!policy.AllowedProviders.Contains(provider))
        {
            return (AiNames.TurnStates.Disabled, AiChatNotices.ProviderDisabled);
        }

        if (connection is null || !connection.IsUsable)
        {
            return (AiNames.TurnStates.ProviderError, AiChatNotices.ConnectionUnusable);
        }

        if (usage is not null && usage.IsOver(connection.MonthlyTokenBudget))
        {
            return (AiNames.TurnStates.LimitReached, AiChatNotices.BudgetReached);
        }

        return null;
    }

    /// <summary>The call as stored: the capability name and its arguments, for the history and the audit view.</summary>
    private static string CallContent(AiToolCallPart call)
    {
        JsonNode? arguments;
        try
        {
            arguments = JsonNode.Parse(call.ArgumentsJson);
        }
        catch (JsonException)
        {
            arguments = new JsonObject();
        }

        return new JsonObject { ["capability"] = call.Name, ["arguments"] = arguments }.ToJsonString();
    }

    private static void Track(List<AiMessage> appended, Result<AiMessage> message)
    {
        if (message.IsSuccess)
        {
            appended.Add(message.Value);
        }
    }

    private readonly record struct TurnOutcome(string TurnState, string? Notice);

    /// <summary>Mutable counters of one turn, read after the session is disposed (diagnostics).</summary>
    private sealed class TurnProgress
    {
        public int Steps { get; set; }
    }
}
