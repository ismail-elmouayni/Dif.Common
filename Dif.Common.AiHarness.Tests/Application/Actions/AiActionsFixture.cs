using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Actions.DecideAiAction;
using Dif.Common.AiHarness.Application.Actions.GetAiAction;
using Dif.Common.AiHarness.Application.Actions.ListAiActions;
using Dif.Common.AiHarness.Application.Actions.ListPendingAiActions;
using Dif.Common.AiHarness.Application.Actions.RecheckAiAction;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Testing.Host;
using Dif.Common.AiHarness.Testing.Stores;
using Dif.Common.AiHarness.Tests.Application.Chat;
using Dif.Common.AiHarness.Tests.Application.Connections;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;
using Microsoft.Extensions.Time.Testing;

namespace Dif.Common.AiHarness.Tests.Application.Actions;

/// <summary>
/// Owns the stores, the executor, the capabilities and the reviewer of the action tests. Pending actions are created by the real executor path, so the
/// stored hash is the one the executor computed. Test classes only arrange a scenario and call one action.
/// </summary>
public sealed class AiActionsFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public AiActionsScenario Actions() => new();
}

/// <summary>A host reviewer whose fingerprint and report the scenario controls.</summary>
public sealed class ScriptedActionReviewer : IAiReviewer
{
    public string Fingerprint { get; set; } = "fp-1";

    /// <summary>When false, the inputs cannot be read: the review binds no fingerprint and the fingerprint read is unavailable.</summary>
    public bool InputsReadable { get; set; } = true;

    /// <summary>When false, the host has no inputs to compare at all (the not-applicable reading).</summary>
    public bool Applicable { get; set; } = true;

    public Task<AiReviewReport?> ReviewAsync(AiReviewRequest request, CancellationToken cancellationToken) =>
        Task.FromResult<AiReviewReport?>(new AiReviewReport(
            [new AiReviewItemDto("amount_mismatch", AiNames.Severities.Warning, "The amount differs from the bank line.", AiNames.FindingSources.ServerCheck)],
            [new AiReviewCheckDto("bank_match", AiNames.CheckStates.Finding)],
            InputsReadable ? Fingerprint : null));

    public Task<AiFingerprintReading> FingerprintAsync(AiReviewRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(Reading());

    private AiFingerprintReading Reading()
    {
        if (!Applicable)
        {
            return new AiFingerprintReading.NotApplicable();
        }

        return InputsReadable ? new AiFingerprintReading.Fingerprint(Fingerprint) : new AiFingerprintReading.Unavailable();
    }
}

public sealed class AiActionsScenario
{
    private static readonly Guid _targetId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _otherUserId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly FakeTimeProvider _clock = new(AiActionsFixture.Now);
    private readonly FakeAiHostContext _host;
    private readonly FakeAiTenantDirectory _tenants = new();
    private readonly InMemoryAiActionStore _actions = new();
    private readonly InMemoryAiConnectionStore _connections = new();
    private readonly InMemoryAiConversationStore _conversations = new();
    private readonly InMemoryAiPolicyStore _policies = new();
    private readonly InMemoryAiAuditStore _audit = new();
    private readonly CountingUnitOfWork _unitOfWork = new();
    private readonly ScriptedActionReviewer _reviewer = new();
    private readonly AiPolicyRuleSet _ruleSet = AiPolicyRuleSet.Default;
    private readonly AiLimitsOptions _limits = new();
    private readonly ExecutionCounter _executions = new();
    private readonly Guid _conversationId = Guid.NewGuid();
    private AiActionRecord? _pending;
    private AiCapabilityRegistry? _registry;
    private AiToolExecutor? _executor;
    private bool _canWrite = true;
    private bool _impersonating;
    private bool _otherUserOwnsAction;

    private Guid ActorId => _otherUserOwnsAction ? _otherUserId : _userId;
    private bool _expireBeforeDecision;
    private bool _changeDataBeforeDecision;
    private bool _changeFingerprintBeforeDecision;
    private bool? _readableAtDecision;
    private bool? _applicableAtDecision;
    private bool _throwOnExecute;
    private bool _transmit;
    private int _version = 1;
    private AiVerificationState _verification = AiVerificationState.Succeeded;
    private bool _built;

    public AiActionsScenario()
    {
        _host = new FakeAiHostContext(_userId, _tenantId);
        _tenants.Add("subject-1", _tenantId, "Test Company", canAdministrate: false);
    }

    public Guid UserId => _userId;

    public Guid TenantId => _tenantId;

    public Guid ActionId => _pending?.Id ?? Guid.Empty;

    public InMemoryAiAuditStore Audit => _audit;

    public int Executions => _executions.Count;

    public int UnitOfWorkSaves => _unitOfWork.Saves;

    public AiActionRecord? Action => _pending;

    public AiActionsScenario AsAdministrator()
    {
        _tenants.Add("subject-1", _tenantId, "Test Company", canAdministrate: true);
        return this;
    }

    public AiActionsScenario WithReadOnlyRights()
    {
        _canWrite = false;
        return this;
    }

    public AiActionsScenario WithImpersonation()
    {
        _impersonating = true;
        return this;
    }

    public AiActionsScenario WithActionOfAnotherUser()
    {
        _otherUserOwnsAction = true;
        return this;
    }

    public AiActionsScenario WithExpiredConfirmation()
    {
        _expireBeforeDecision = true;
        return this;
    }

    public AiActionsScenario WithChangedData()
    {
        _changeDataBeforeDecision = true;
        return this;
    }

    public AiActionsScenario WithChangedReviewFingerprint()
    {
        _changeFingerprintBeforeDecision = true;
        return this;
    }

    /// <summary>The inputs cannot be read, both when the confirmation is created (if called before it) and at decision time.</summary>
    public AiActionsScenario WithUnreadableInputs()
    {
        _reviewer.InputsReadable = false;
        return this;
    }

    /// <summary>Whether the inputs can be read at decision time; applied after the confirmation exists, so creation and decision can differ.</summary>
    public AiActionsScenario WithInputsReadableAtDecision(bool readable)
    {
        _readableAtDecision = readable;
        return this;
    }

    /// <summary>The host has nothing to compare at decision time (the not-applicable reading).</summary>
    public AiActionsScenario WithNotApplicableAtDecision()
    {
        _applicableAtDecision = false;
        return this;
    }

    public AiActionsScenario WithTransmitLevel()
    {
        _transmit = true;
        return this;
    }

    public AiActionsScenario WithFailingExecution()
    {
        _throwOnExecute = true;
        return this;
    }

    public AiActionsScenario WithVerification(AiVerificationState state)
    {
        _verification = state;
        return this;
    }

    public async Task<Result<AiActionResponse>> GetAsync(Guid? actionId = null)
    {
        Build();
        return await new GetAiActionQueryHandler(_host, _actions)
            .HandleAsync(new GetAiActionQuery(_tenantId, actionId ?? ActionId), CancellationToken.None);
    }

    public async Task<Result<PendingAiActionsResponse>> ListPendingAsync()
    {
        Build();
        return await new ListPendingAiActionsQueryHandler(_host, _actions, _clock)
            .HandleAsync(new ListPendingAiActionsQuery(_tenantId), CancellationToken.None);
    }

    public async Task<Result<AiPagedResponse<AiActionAuditResponse>>> ListLogAsync(string? status = null, string? accessMode = null)
    {
        Build();
        return await new ListAiActionsQueryHandler(_host, _tenants, _actions)
            .HandleAsync(new ListAiActionsQuery(_tenantId, Status: status, AccessMode: accessMode), CancellationToken.None);
    }

    public async Task<Result<AiActionResponse>> DecideAsync(bool approve, bool attest = true)
    {
        Build();
        if (_expireBeforeDecision)
        {
            _clock.Advance(TimeSpan.FromMinutes(_limits.ConfirmationTtlMinutes + 1));
        }

        if (_changeDataBeforeDecision)
        {
            _version = 2;
        }

        if (_changeFingerprintBeforeDecision)
        {
            _reviewer.Fingerprint = "fp-2";
        }

        if (_readableAtDecision is { } readable)
        {
            _reviewer.InputsReadable = readable;
        }

        if (_applicableAtDecision is { } applicable)
        {
            _reviewer.Applicable = applicable;
        }

        return await Decide().HandleAsync(new DecideAiActionCommand(_tenantId, ActionId, approve, attest), CancellationToken.None);
    }

    public async Task<Result<AiActionResponse>> RecheckAsync()
    {
        Build();
        return await new RecheckAiActionCommandHandler(_host, _actions, _registry!, _executor!, new NoMediator(), _unitOfWork, _clock)
            .HandleAsync(new RecheckAiActionCommand(_tenantId, ActionId), CancellationToken.None);
    }

    /// <summary>Stores the stored state and one pending action made by the executor, as the model's write call would make it.</summary>
    private void Build()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        _host.TenantId = _tenantId;
        _host.Rights = new AiMemberRights(CanRead: true, CanWrite: _canWrite, IsImpersonating: _impersonating);

        var conversation = AiConversation.Start(_conversationId, ActorId, _tenantId, AiProviderId.Anthropic, "model-a", AiActionsFixture.Now).Value;
        _conversations.Add(conversation);

        var connection = AiProviderConnection.Create(Guid.NewGuid(), ActorId, AiProviderId.Anthropic, "ciphertext", "1234", "model-a", null).Value;
        connection.GiveConsent(AiActionsFixture.Now);
        connection.RecordTestResult(AiConnectionStatus.Connected, true, AiActionsFixture.Now);
        connection.Activate();
        _connections.Add(connection);

        var policy = TenantAiPolicy.Create(_tenantId);
        policy.SetEnabled(true);
        policy.SetAllowedProviders([AiProviderId.Anthropic]);
        policy.SetRule(_reading, AiEffectLevel.Read, AiPolicyDecision.Allowed, _ruleSet);
        policy.SetRule(_writing, AiEffectLevel.Validate, AiPolicyDecision.RequireConfirmation, _ruleSet);
        policy.SetRule(_writing, AiEffectLevel.Transmit, AiPolicyDecision.RequireConfirmation, _ruleSet);
        _policies.Add(policy);

        _registry = new AiCapabilityRegistry([WriteCapability()]);
        _executor = new AiToolExecutor(
            _host,
            _registry,
            new AiProviderCatalog([AiBuiltInProviders.Anthropic, AiBuiltInProviders.ExternalMcp]),
            _connections,
            _policies,
            _conversations,
            _actions,
            _audit,
            new NoMediator(),
            new RecordingAiChangeScrubber(),
            _reviewer,
            _ruleSet,
            _limits,
            _clock);

        var toolName = _transmit ? "transmit_item" : "write_item";
        var result = _executor.ExecuteAsync(
            new AiToolInvocation(ActorId, _conversationId, AiProviderId.Anthropic, "model-a", "call-1", toolName, "{\"label\":\"x\"}", 0),
            CancellationToken.None).GetAwaiter().GetResult();
        _pending = result.Action;
    }

    private AiCapability WriteCapability() => new(
        _transmit ? "transmit_item" : "write_item",
        "Writes an item",
        AiSchema.ForObject(AiSchemaField.Text("label", "Label", required: true)),
        _writing,
        _transmit ? AiEffectLevel.Transmit : AiEffectLevel.Validate,
        AiRequiredRight.Write,
        _ =>
        {
            _executions.Increment();
            return _throwOnExecute
                ? throw new TimeoutException("The provider did not answer.")
                : Task.FromResult(Result.Ok<object>(new { written = true }));
        },
        _ => Task.FromResult(Result.Ok(new AiTargetSnapshot(
            JsonNode.Parse($"{{\"version\":{_version}}}"),
            [new AiConfirmationLine("Label", "x")],
            [],
            [_targetId]))),
        _ => Task.FromResult(new AiVerification(_verification, "Checked against the stored item.", [_targetId])),
        ChecksReview: true,
        SummarizeResult: _ => "Item written.");

    private DecideAiActionCommandHandler Decide() => new(
        _host,
        _actions,
        _executor!,
        _registry!,
        _reviewer,
        new NoMediator(),
        _unitOfWork,
        _clock);

    private static readonly AiCapabilityFamily _reading = new("Reading");
    private static readonly AiCapabilityFamily _writing = new("Writing");
}
