using System.Globalization;
using System.Text.Json;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Chat.SendAiMessage;

/// <summary>The platform-managed branch: local preflight, the gate, the tool session factory and the diagnostics row of each turn.</summary>
public sealed partial class SendAiMessageCommandHandler
{
    /// <summary>
    /// The checks of a platform-managed turn before any slot is taken: policy, offer, validation, and the model reference frozen in the conversation (a
    /// changed model is never attributed silently).
    /// </summary>
    private (string State, string Notice)? PlatformBlocked(TenantAiPolicy policy, AiConversation conversation)
    {
        if (!policy.IsOperational)
        {
            return (AiNames.TurnStates.Disabled, AiChatNotices.Disabled);
        }

        if (!policy.AllowedProviders.Contains(conversation.Provider))
        {
            return (AiNames.TurnStates.Disabled, AiChatNotices.ProviderDisabled);
        }

        if (!_local.Offered)
        {
            return (AiNames.TurnStates.ProviderError, AiChatNotices.LocalNotOffered);
        }

        if (!_local.CanStartConversation)
        {
            return (AiNames.TurnStates.ProviderError, AiChatNotices.LocalNotValidated);
        }

        var reference = _local.ModelRef;
        if (reference.IsFailed)
        {
            return (AiNames.TurnStates.ProviderError, AiChatNotices.LocalConfigurationInvalid);
        }

        if (!string.Equals(conversation.ModelId, reference.Value.ToString(), StringComparison.Ordinal))
        {
            return (AiNames.TurnStates.ProviderError, string.Format(CultureInfo.InvariantCulture, AiServerTexts.Get("Turn.ModelChanged"), conversation.ModelId, reference.Value));
        }

        return null;
    }

    /// <summary>
    /// The cached status read before a platform turn: anything but ready ends the turn with its reason and no model call. Busy is not a refusal: it
    /// means a slot is held, and the turn then waits in the gate queue.
    /// </summary>
    private async Task<(string State, string Notice)?> PreflightAsync(CancellationToken cancellationToken)
    {
        if (localStatus is null)
        {
            return (AiNames.TurnStates.ProviderError, AiServerTexts.Get("Turn.LocalStatusUnknown"));
        }

        var status = await localStatus.GetStatusAsync(cancellationToken);
        if (status.State is AiNames.LocalStates.Ready or AiNames.LocalStates.Busy)
        {
            return null;
        }

        return (AiNames.TurnStates.ProviderError, string.IsNullOrWhiteSpace(status.Message) ? AiServerTexts.Get("Turn.LocalNotReady") : status.Message);
    }

    /// <summary>The factory of the transport the provider uses: a registered one from the host, or the direct one for keyed providers.</summary>
    private IAiToolSessionFactory? FactoryFor(AiProviderId provider, AiProviderAuthMode authMode)
    {
        var transport = authMode == AiProviderAuthMode.PlatformManaged ? AiToolTransport.Mcp : AiToolTransport.Direct;
        var registered = sessionFactories?.FirstOrDefault(factory => factory.Transport == transport);
        if (registered is not null)
        {
            return registered;
        }

        return transport == AiToolTransport.Direct
            ? new DirectToolSessionFactory(executor, registry, providers, host, ruleSet)
            : null;
    }

    private async Task<bool> SuspendedDuringTurnAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var current = await policies.FindAsync(tenantId, cancellationToken);
        return current is not null && !current.IsOperational;
    }

    /// <summary>One diagnostics row per platform turn: steps, tool names and statuses, durations and limits. No arguments, results or credentials.</summary>
    private void RecordTurnDiagnostics(AiConversation conversation, TurnOutcome outcome, AiToolSessionTrace trace, int steps, TimeSpan queueWait, DateTimeOffset startedAt)
    {
        if (audit is null)
        {
            return;
        }

        var details = JsonSerializer.Serialize(new
        {
            provider = conversation.Provider.Value,
            modelRef = conversation.ModelId,
            steps,
            tools = trace.Calls.Select(call => new { name = call.Name, status = call.Status, durationMs = call.DurationMs }).ToList(),
            mcp = new { initialized = trace.Initialized, toolsListed = trace.ToolsListed, calls = trace.Calls.Count },
            limitReached = outcome.TurnState == AiNames.TurnStates.LimitReached,
            result = outcome.TurnState,
            durationMs = (long)(clock.GetUtcNow() - startedAt).TotalMilliseconds,
            queueWaitMs = (long)queueWait.TotalMilliseconds,
        }, AiJson.Options);
        audit.Record(conversation.TenantId, "ai.turn", "AiConversation", conversation.Id.ToString(), details);
    }
}
