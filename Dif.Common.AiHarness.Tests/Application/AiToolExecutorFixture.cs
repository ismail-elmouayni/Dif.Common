using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Testing.Host;
using Dif.Common.AiHarness.Testing.Stores;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;
using Microsoft.Extensions.Time.Testing;

namespace Dif.Common.AiHarness.Tests.Application;

/// <summary>Owns the stores, the host and the executor of the executor tests. Test classes only describe the scenario and call one action.</summary>
public sealed class AiToolExecutorFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    public static readonly AiCapabilityFamily Reading = new("Reading");
    public static readonly AiCapabilityFamily Writing = new("Writing");

    public AiToolExecutorScenario Execution() => new();
}

public sealed class AiToolExecutorScenario
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly InMemoryAiConnectionStore _connections = new();
    private readonly InMemoryAiConversationStore _conversations = new();
    private readonly InMemoryAiActionStore _actions = new();
    private readonly InMemoryAiPolicyStore _policies = new();
    private readonly InMemoryAiAuditStore _audit = new();
    private readonly RecordingAiChangeScrubber _scrubber = new();
    private readonly FakeAiHostContext _host;
    private readonly List<AiCapability> _capabilities = [];
    private readonly AiLimitsOptions _limits = new();
    private bool _tenantEstablished = true;
    private bool _policyEnabled = true;
    private bool _providerAllowed = true;
    private bool _keyedConnection = true;
    private AiMemberRights _rights = new(CanRead: true, CanWrite: true, IsImpersonating: false);
    private int _executions;

    public AiToolExecutorScenario()
    {
        _host = new FakeAiHostContext(_userId, _tenantId);
    }

    public AiToolExecutorScenario WithoutTenant()
    {
        _tenantEstablished = false;
        return this;
    }

    public AiToolExecutorScenario WithAiDisabled()
    {
        _policyEnabled = false;
        return this;
    }

    public AiToolExecutorScenario WithProviderNotAllowed()
    {
        _providerAllowed = false;
        return this;
    }

    public AiToolExecutorScenario WithoutConnection()
    {
        _keyedConnection = false;
        return this;
    }

    public AiToolExecutorScenario WithRights(AiMemberRights rights)
    {
        _rights = rights;
        return this;
    }

    public AiToolExecutorScenario WithCallLimit(int maxCalls)
    {
        _limits.MaxToolCallsPerTurn = maxCalls;
        return this;
    }

    public AiToolExecutorScenario Build()
    {
        if (_tenantEstablished)
        {
            _host.TenantId = _tenantId;
        }
        else
        {
            _host.TenantId = null;
        }

        _host.Rights = _rights;
        return this;
    }

    public Guid UserId => _userId;

    public Guid TenantId => _tenantId;

    public int Executions => _executions;

    public InMemoryAiActionStore Actions => _actions;

    public InMemoryAiAuditStore Audit => _audit;

    public RecordingAiChangeScrubber Scrubber => _scrubber;

    public AiCapability ReadCapability() => new(
        "list_items",
        "Lists items",
        AiSchema.ForObject(AiSchemaField.Text("label", "Label"), AiSchemaField.Uuid("itemId", "Item")),
        AiToolExecutorFixture.Reading,
        AiEffectLevel.Read,
        AiRequiredRight.Read,
        call =>
        {
            Interlocked.Increment(ref _executions);
            return Task.FromResult(Result.Ok<object>(new { tenant = call.TenantId, count = 2 }));
        });

    public AiCapability ValidateCapability() => new(
        "write_item",
        "Writes an item",
        AiSchema.ForObject(AiSchemaField.Text("label", "Label", required: true)),
        AiToolExecutorFixture.Writing,
        AiEffectLevel.Validate,
        AiRequiredRight.Write,
        call =>
        {
            Interlocked.Increment(ref _executions);
            return Task.FromResult(Result.Ok<object>(new { written = true }));
        },
        _ => Task.FromResult(Result.Ok(new AiTargetSnapshot(null, [new AiConfirmationLine("Label", "x")], [], []))),
        _ => Task.FromResult(new AiVerification(AiVerificationState.NotDone, "not done", [])));

    public AiToolExecutorScenario WithCapability(AiCapability capability)
    {
        _capabilities.Add(capability);
        return this;
    }

    public AiToolExecutorScenario WithDefaultCapabilities() => WithCapability(ReadCapability()).WithCapability(ValidateCapability());

    /// <summary>Builds the stores of the scenario, then runs one call of the executor as the model would make it.</summary>
    public async Task<AiToolResult> ExecuteAsync(string capabilityName, string argumentsJson, int callsBeforeThisOne = 0)
    {
        Build();
        var executor = CreateExecutor(out var conversationId);
        var invocation = new AiToolInvocation(
            _userId,
            conversationId,
            AiProviderId.Anthropic,
            "model-a",
            "call-1",
            capabilityName,
            argumentsJson,
            callsBeforeThisOne);
        return await executor.ExecuteAsync(invocation, CancellationToken.None);
    }

    private AiToolExecutor CreateExecutor(out Guid conversationId)
    {
        var registry = new AiCapabilityRegistry(_capabilities.Count == 0 ? [ReadCapability(), ValidateCapability()] : _capabilities);
        var providers = new AiProviderCatalog([AiBuiltInProviders.Anthropic, AiBuiltInProviders.ExternalMcp]);
        var clock = new FakeTimeProvider(AiToolExecutorFixture.Now);

        var conversation = AiConversation.Start(Guid.NewGuid(), _userId, _tenantId, AiProviderId.Anthropic, "model-a", AiToolExecutorFixture.Now).Value;
        _conversations.Add(conversation);
        conversationId = conversation.Id;

        if (_keyedConnection)
        {
            var connection = AiProviderConnection.Create(Guid.NewGuid(), _userId, AiProviderId.Anthropic, "ciphertext", "wxyz", "model-a", AiToolExecutorFixture.Now).Value;
            connection.RecordTestResult(AiConnectionStatus.Connected, true, AiToolExecutorFixture.Now);
            connection.Activate();
            _connections.Add(connection);
        }

        var policy = TenantAiPolicy.Create(_tenantId);
        if (_policyEnabled)
        {
            policy.SetEnabled(true);
        }

        if (_providerAllowed)
        {
            policy.SetAllowedProviders([AiProviderId.Anthropic]);
        }

        var ruleSet = AiPolicyRuleSet.Default;
        policy.SetRule(AiToolExecutorFixture.Reading, AiEffectLevel.Read, AiPolicyDecision.Allowed, ruleSet);
        policy.SetRule(AiToolExecutorFixture.Writing, AiEffectLevel.Validate, AiPolicyDecision.RequireConfirmation, ruleSet);
        _policies.Add(policy);

        return new AiToolExecutor(
            _host,
            registry,
            providers,
            _connections,
            _policies,
            _conversations,
            _actions,
            _audit,
            new NoMediator(),
            _scrubber,
            new UnavailableAiReviewer(),
            ruleSet,
            _limits,
            clock);
    }
}
