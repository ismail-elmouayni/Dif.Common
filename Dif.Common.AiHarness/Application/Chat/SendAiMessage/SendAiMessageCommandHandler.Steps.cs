using System.Globalization;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Chat.SendAiMessage;

/// <summary>The steps of a turn: model calls, tool batches, stop and deadline checks, and provider failures.</summary>
public sealed partial class SendAiMessageCommandHandler
{
    private async Task<TurnOutcome> RunStepsAsync(
        AiConversation conversation,
        Guid userId,
        TenantAiPolicy policy,
        AiProviderConnection? connection,
        IAiToolSession session,
        AiTurnWebSearch? webSearch,
        AiMemberRights rights,
        AiProviderAuthMode authMode,
        List<AiMessage> appended,
        CancellationTokenSource turn,
        TurnProgress progress,
        CancellationToken cancellationToken)
    {
        var tenantId = conversation.TenantId;
        var platform = authMode == AiProviderAuthMode.PlatformManaged;
        var deadline = clock.GetUtcNow().AddSeconds(limits.TurnTimeoutSeconds);
        var adapter = AiProviderAdapters.Find(adapters, conversation.Provider);
        if (adapter is null)
        {
            return new TurnOutcome(AiNames.TurnStates.ProviderError, AiChatNotices.ProviderUnavailable);
        }

        string? apiKey = null;
        if (!platform)
        {
            if (connection is null)
            {
                return new TurnOutcome(AiNames.TurnStates.ProviderError, AiChatNotices.ConnectionUnusable);
            }

            try
            {
                apiKey = protector.Unprotect(connection.KeyCiphertext);
            }
            catch (AiSecretUnreadableException)
            {
                connection.MarkRevoked(clock.GetUtcNow());
                return new TurnOutcome(AiNames.TurnStates.ProviderError, AiChatNotices.KeyUnreadable);
            }
        }

        webSearch?.UseKey(apiKey);
        var permitted = AiToolPermissions.Permitted(registry, policy, conversation.Provider, authMode, rights, ruleSet, webSearch is not null);
        var tools = await session.ListToolsAsync(turn.Token);
        var tenantName = await tenants.FindTenantNameAsync(tenantId, cancellationToken);
        var system = AiSystemPrompt.Build(
            prompt,
            tenantName ?? prompt.TenantNoun,
            conversation.Provider.Value,
            permitted.Select(item => $"{item.Capability.Family.Name} / {item.Capability.Level} : {item.Decision}"));

        var images = new AiTurnImages(adapter.SupportsToolImages, limits.MaxImagesPerTurn);
        while (true)
        {
            if (turn.IsCancellationRequested || clock.GetUtcNow() >= deadline)
            {
                return await StoppedOrTimedOutAsync(conversation, userId, cancellationToken);
            }

            if (await conversations.FindStopRequestedAtAsync(conversation.Id, userId, tenantId, cancellationToken) is not null)
            {
                return Stopped();
            }

            if (platform && await SuspendedDuringTurnAsync(tenantId, cancellationToken))
            {
                return new TurnOutcome(AiNames.TurnStates.Disabled, AiChatNotices.Disabled);
            }

            var request = new AiChatRequest(
                conversation.ModelId,
                system,
                AiConversationHistory.Build(conversation.Messages, limits.MaxHistoryMessages, images),
                tools,
                limits.MaxOutputTokens);
            AiChatResponse response;
            progress.Steps++;
            try
            {
                response = await adapter.CompleteAsync(apiKey, request, turn.Token);
            }
            catch (OperationCanceledException) when (turn.IsCancellationRequested)
            {
                return await StoppedOrTimedOutAsync(conversation, userId, cancellationToken);
            }
            catch (AiProviderException exception) when (exception.Kind == AiProviderErrorKind.Other && images.AnyShown)
            {
                // A model without vision refuses the whole request: the turn goes on once without the images, and the model is told it cannot see them.
                images.MarkUnreadable();
                continue;
            }
            catch (AiProviderException exception)
            {
                return ProviderFailed(connection, exception);
            }

            if (connection is not null)
            {
                await _budget.RecordUsageAsync(userId, response.Usage.Total, cancellationToken);
            }

            if (response.Text.Length > 0)
            {
                Track(appended, conversation.Append(Guid.NewGuid(), AiMessageKind.Assistant, response.Text, clock.GetUtcNow()));
            }

            if (response.Truncated && response.ToolCalls.Count > 0)
            {
                // The output limit cut a tool call: its arguments are incomplete, so it is neither run nor kept in the history.
                return new TurnOutcome(AiNames.TurnStates.LimitReached, AiChatNotices.Truncated);
            }

            if (response.ToolCalls.Count == 0)
            {
                return new TurnOutcome(AiNames.TurnStates.Completed, null);
            }

            var batch = new List<(AiToolCallPart Call, AiToolResult Result)>();
            foreach (var call in response.ToolCalls)
            {
                batch.Add((call, await CallOrInterruptAsync(session, call, turn)));
            }

            // Every call is stored before its results, so the history keeps the pairing that the providers require.
            foreach (var (call, result) in batch)
            {
                Track(appended, conversation.Append(Guid.NewGuid(), AiMessageKind.ToolCall, CallContent(call), clock.GetUtcNow(), call.Id, result.Action?.Id, call.ProviderMetadata));
            }

            foreach (var (call, result) in batch)
            {
                images.Add(call.Id, result);
                Track(appended, conversation.Append(Guid.NewGuid(), AiMessageKind.ToolResult, result.ResultJson, clock.GetUtcNow(), call.Id, result.Action?.Id));
                if (result.Status == AiNames.ToolStatuses.Completed && registry.TryGet(call.Name, out var capability) && capability.Level == AiEffectLevel.Propose)
                {
                    Track(appended, conversation.Append(Guid.NewGuid(), AiMessageKind.Proposal, result.ResultJson, clock.GetUtcNow(), call.Id, result.Action?.Id));
                }

                if (result.Status == AiNames.ToolStatuses.AwaitingConfirmation)
                {
                    Track(appended, conversation.Append(Guid.NewGuid(), AiMessageKind.Confirmation, AiChatNotices.ConfirmationNeeded, clock.GetUtcNow(), call.Id, result.Action?.Id));
                }
            }

            await unitOfWork.SaveChangesAsync(CancellationToken.None);
            // After the save: the usage row of a new month may have been created by the completion above.
            if (connection is not null && webSearch?.TakeUsage() is { Total: > 0 } searchUsage)
            {
                await _budget.RecordUsageAsync(userId, searchUsage.Total, CancellationToken.None);
            }

            if (turn.IsCancellationRequested)
            {
                // A stop or the deadline reached the batch: the calls that ran are saved above, and the turn ends here.
                return await StoppedOrTimedOutAsync(conversation, userId, cancellationToken);
            }

            if (batch.Any(item => item.Result.Action?.ReasonCode == "tool_call_limit"))
            {
                return new TurnOutcome(
                    AiNames.TurnStates.LimitReached,
                    string.Format(CultureInfo.InvariantCulture, AiServerTexts.Get("Turn.ToolLimit"), limits.MaxToolCallsPerTurn));
            }

            if (batch.Any(item => item.Result.Status == AiNames.ToolStatuses.AwaitingConfirmation))
            {
                return new TurnOutcome(AiNames.TurnStates.AwaitingConfirmation, AiChatNotices.ConfirmationPending);
            }

            if (connection is not null && await _budget.IsExceededAsync(userId, connection, cancellationToken))
            {
                return new TurnOutcome(AiNames.TurnStates.LimitReached, AiChatNotices.BudgetReached);
            }
        }
    }

    /// <summary>
    /// Runs one call of a batch. A call the turn has not started when a stop or the deadline reaches it is not run: it gets an interrupted result, so
    /// the history keeps its pairing. A call that completed keeps its own result (an executed action is not cancelled).
    /// </summary>
    private static async Task<AiToolResult> CallOrInterruptAsync(IAiToolSession session, AiToolCallPart call, CancellationTokenSource turn)
    {
        if (turn.IsCancellationRequested)
        {
            return Interrupted(AiChatNotices.NotInterrupted);
        }

        try
        {
            return await session.CallAsync(call, turn.Token);
        }
        catch (OperationCanceledException) when (turn.IsCancellationRequested)
        {
            return Interrupted(AiChatNotices.Interrupted);
        }
    }

    private static AiToolResult Interrupted(string message) => new(
        AiNames.ToolStatuses.Failed,
        AiToolError.Interrupted(message).ToPayload("interrupted").ToJsonString(),
        null);

    private async Task<TurnOutcome> StoppedOrTimedOutAsync(AiConversation conversation, Guid userId, CancellationToken cancellationToken)
    {
        var stopAt = await conversations.FindStopRequestedAtAsync(conversation.Id, userId, conversation.TenantId, cancellationToken);
        return stopAt is not null || conversation.StopRequested
            ? Stopped()
            : new TurnOutcome(AiNames.TurnStates.LimitReached, AiChatNotices.TimeLimit);
    }

    private static TurnOutcome Stopped() => new(AiNames.TurnStates.Stopped, AiChatNotices.Stopped);

    /// <summary>Maps a provider failure to the turn state and a safe notice. A revoked key is recorded on the connection; no other provider is tried.</summary>
    private TurnOutcome ProviderFailed(AiProviderConnection? connection, AiProviderException exception)
    {
        if (exception.Kind == AiProviderErrorKind.ContextExceeded)
        {
            return new TurnOutcome(AiNames.TurnStates.LimitReached, AiChatNotices.ContextLimit);
        }

        if (connection is null)
        {
            // Platform-managed: the failure is the engine's, and it is reported as such; there is no key to revoke.
            return exception.Kind switch
            {
                AiProviderErrorKind.Overloaded => new TurnOutcome(AiNames.TurnStates.Busy, AiChatNotices.Busy),
                AiProviderErrorKind.Auth => new TurnOutcome(AiNames.TurnStates.ProviderError, AiChatNotices.LocalEngineRefused),
                _ => new TurnOutcome(AiNames.TurnStates.ProviderError, AiChatNotices.LocalInferenceError),
            };
        }

        var notice = exception.Kind switch
        {
            AiProviderErrorKind.Auth => RevokeConnection(connection),
            AiProviderErrorKind.ModelNotFound => AiChatNotices.ModelUnavailable,
            AiProviderErrorKind.RateLimited => AiChatNotices.RateLimited,
            _ => AiChatNotices.ProviderNoAnswer,
        };
        return new TurnOutcome(AiNames.TurnStates.ProviderError, notice);
    }

    private string RevokeConnection(AiProviderConnection connection)
    {
        connection.MarkRevoked(clock.GetUtcNow());
        return AiChatNotices.KeyRevoked;
    }
}
