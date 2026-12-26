using System.Diagnostics;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>The direct tool session of one turn. Counts its own calls so the executor applies the per-turn limit.</summary>
internal sealed class DirectToolSession(
    AiTurnContext turn,
    AiToolExecutor executor,
    AiCapabilityRegistry registry,
    AiProviderAuthMode authMode,
    AiMemberRights rights,
    AiPolicyRuleSet ruleSet) : IAiToolSession
{
    private readonly AiToolSessionTrace _trace = new();
    private int _calls;

    public AiToolSessionTrace Trace => _trace;

    public Task<IReadOnlyList<AiToolDeclaration>> ListToolsAsync(CancellationToken cancellationToken)
    {
        var tools = AiToolPermissions.Permitted(registry, turn.Policy, turn.Provider, authMode, rights, ruleSet, turn.WebSearch is not null)
            .Select(item => new AiToolDeclaration(item.Capability.Name, item.Capability.Description, item.Capability.InputSchema.DeepClone().AsObject()))
            .ToList();
        _trace.MarkInitialized();
        _trace.MarkToolsListed(tools.Count);
        return Task.FromResult<IReadOnlyList<AiToolDeclaration>>(tools);
    }

    public async Task<AiToolResult> CallAsync(AiToolCallPart toolCall, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(toolCall);
        var started = Stopwatch.GetTimestamp();
        var result = await executor.ExecuteAsync(
            new AiToolInvocation(turn.UserId, turn.ConversationId, turn.Provider, turn.ModelId, toolCall.Id, toolCall.Name, toolCall.ArgumentsJson, _calls) { WebSearch = turn.WebSearch },
            cancellationToken);
        _calls++;
        _trace.RecordCall(toolCall.Name, result.Status, Stopwatch.GetElapsedTime(started));
        return result;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
