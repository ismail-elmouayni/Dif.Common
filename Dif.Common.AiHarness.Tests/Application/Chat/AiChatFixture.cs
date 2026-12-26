using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Chat.DeleteAiConversation;
using Dif.Common.AiHarness.Application.Chat.ListAiConversations;
using Dif.Common.AiHarness.Application.Chat.ListAiMessages;
using Dif.Common.AiHarness.Application.Chat.SendAiMessage;
using Dif.Common.AiHarness.Application.Chat.StartAiConversation;
using Dif.Common.AiHarness.Application.Chat.StopAiTurn;
using Dif.Common.AiHarness.Application.Connections;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Testing.Host;
using Dif.Common.AiHarness.Testing.Stores;
using Dif.Common.AiHarness.Tests.Application.Connections;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;
using Microsoft.Extensions.Time.Testing;

namespace Dif.Common.AiHarness.Tests.Application.Chat;

/// <summary>Owns the stores, the scripted provider, the capabilities and the handlers of the chat tests. Test classes only arrange and call one action.</summary>
public sealed class AiChatFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    public static readonly AiCapabilityFamily Reading = new("Reading");
    public static readonly AiCapabilityFamily Writing = new("Writing");

    public AiChatScenario Chat() => new();

    public static AiCapability ReadItems(Action onExecute) => new(
        "list_items",
        "Lists items",
        AiSchema.ForObject(AiSchemaField.Text("label", "Label")),
        Reading,
        AiEffectLevel.Read,
        AiRequiredRight.Read,
        call =>
        {
            onExecute();
            return Task.FromResult(Result.Ok<object>(new { count = 2 }));
        });

    /// <summary>A read tool that returns this many small images with its result.</summary>
    public static AiCapability ShowPhotos(int count) => new(
        "show_photos",
        "Shows the photos of an item",
        AiSchema.ForObject(),
        Reading,
        AiEffectLevel.Read,
        AiRequiredRight.Read,
        _ => Task.FromResult(Result.Ok<object>(new AiToolContent(new { item = "a" }, [.. Enumerable.Repeat(Photo(), count)]))));

    public static AiImage Photo() => AiImage.TryCreate([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3])!;

    public static AiCapability SearchWeb() => AiWebSearchCapability.Create("search_web", "Searches the web", "The question", Reading, "FR");

    public static AiWebSearchAnswer Found(string url = "https://shop.example/vest") =>
        new("It costs 900 euros.", [new AiWebSource("The shop", url)], new AiUsage(100, 20));

    public static AiCapability WriteItem() => new(
        "write_item",
        "Writes an item",
        AiSchema.ForObject(AiSchemaField.Text("label", "Label", required: true)),
        Writing,
        AiEffectLevel.Validate,
        AiRequiredRight.Write,
        _ => Task.FromResult(Result.Ok<object>(new { written = true })),
        _ => Task.FromResult(Result.Ok(new AiTargetSnapshot(null, [new AiConfirmationLine("Label", "x")], [], []))),
        _ => Task.FromResult(new AiVerification(AiVerificationState.NotDone, "not done", [])));
}

/// <summary>A provider adapter that answers with scripted completions, in order, and records every request it received.</summary>
public sealed class ScriptedChatAdapter(AiProviderId provider) : IAiProviderAdapter
{
    private readonly Queue<AiChatResponse> _replies = new();

    public AiProviderId Provider { get; } = provider;

    public List<AiChatRequest> Requests { get; } = [];

    public AiProviderErrorKind? Failure { get; set; }

    public bool SupportsToolImages { get; set; } = true;

    /// <summary>Simulates a model without vision: every request that carries an image is refused.</summary>
    public bool RefusesImages { get; set; }

    public bool SupportsWebSearch { get; set; } = true;

    public List<AiWebSearchRequest> Searches { get; } = [];

    /// <summary>The outcome of every web search; it may throw.</summary>
    public Func<AiWebSearchAnswer> SearchOutcome { get; set; } = () => AiChatFixture.Found();

    public Task<AiWebSearchAnswer> SearchWebAsync(string? apiKey, AiWebSearchRequest request, CancellationToken cancellationToken)
    {
        Searches.Add(request);
        return Task.FromResult(SearchOutcome());
    }

    /// <summary>The tool results of one recorded request.</summary>
    public IReadOnlyList<AiToolResultPart> ResultsOf(int request) =>
        [.. Requests[request].Messages.SelectMany(message => message.Parts).OfType<AiToolResultPart>()];

    public int CompleteCalls => Requests.Count;

    public ScriptedChatAdapter Reply(AiChatResponse response)
    {
        _replies.Enqueue(response);
        return this;
    }

    public Task<IReadOnlyList<string>> ListModelIdsAsync(string? apiKey, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(["model-a"]);

    public Task<AiChatResponse> CompleteAsync(string? apiKey, AiChatRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        if (Failure is { } kind)
        {
            throw new AiProviderException(kind);
        }

        if (RefusesImages && ResultsOf(Requests.Count - 1).Any(result => result.Images.Count > 0))
        {
            throw new AiProviderException(AiProviderErrorKind.Other);
        }

        return Task.FromResult(_replies.Count > 0 ? _replies.Dequeue() : Text("Done."));
    }

    public static AiChatResponse Text(string text) => new([new AiTextPart(text)], AiUsage.None);

    public static AiChatResponse ToolCall(string name, string argumentsJson, bool truncated = false, string id = "call-1") =>
        new([new AiToolCallPart(id, name, argumentsJson)], new AiUsage(3, 4), truncated);
}

public sealed class AiChatScenario
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly FakeTimeProvider _clock = new(AiChatFixture.Now);
    private readonly FakeAiHostContext _host;
    private readonly InMemoryAiConversationStore _conversations = new();
    private readonly InMemoryAiConnectionStore _connections = new();
    private readonly InMemoryAiPolicyStore _policies = new();
    private readonly InMemoryAiActionStore _actions = new();
    private readonly InMemoryAiAuditStore _audit = new();
    private readonly InMemoryAiSecretProtector _protector = new();
    private readonly AiTurnRegistry _turns = new();
    private readonly CountingUnitOfWork _unitOfWork = new();
    private readonly ScriptedChatAdapter _adapter = new(AiProviderId.Anthropic);
    private readonly AiLimitsOptions _limits = new();
    private readonly AiPromptOptions _prompt = new() { Persona = "the test assistant", TenantNoun = "company" };
    private readonly FakeAiTenantDirectory _tenants = new();
    private readonly List<AiCapability> _capabilities = [];
    private readonly AiPolicyRuleSet _ruleSet = AiPolicyRuleSet.Default;
    private readonly ExecutionCounter _executions = new();
    private bool _connectionUsable = true;
    private bool _connectionExists = true;
    private bool _unreadableKey;
    private bool _conversationExists;
    private bool _conversationOfOtherUser;
    private bool _conversationExpired;
    private bool _stopRequested;
    private bool _policyEnabled = true;
    private bool _policySuspended;
    private bool _providerAllowed = true;
    private bool _impersonating;
    private AiPolicyDecision _readingDecision = AiPolicyDecision.Allowed;
    private int? _budget;
    private long _budgetUsed;
    private AiConversation? _conversation;
    private bool _built;

    public AiChatScenario()
    {
        _host = new FakeAiHostContext(_userId, _tenantId);
        _tenants.Add("subject-1", _tenantId, "Test Company", canAdministrate: true);
        _capabilities.Add(AiChatFixture.ReadItems(() => _executions.Increment()));
    }

    public Guid UserId => _userId;

    public Guid TenantId => _tenantId;

    public Guid ConversationId => _conversation?.Id ?? Guid.Empty;

    public ScriptedChatAdapter Adapter => _adapter;

    public InMemoryAiConversationStore Conversations => _conversations;

    public InMemoryAiConnectionStore Connections => _connections;

    public InMemoryAiAuditStore Audit => _audit;

    public InMemoryAiActionStore Actions => _actions;

    public int Executions => _executions.Count;

    public int UnitOfWorkSaves => _unitOfWork.Saves;

    public AiConversation? Conversation => _conversation;

    public AiChatScenario WithConversation()
    {
        _conversationExists = true;
        return this;
    }

    public AiChatScenario WithConversationOfAnotherUser()
    {
        _conversationExists = true;
        _conversationOfOtherUser = true;
        return this;
    }

    public AiChatScenario WithExpiredConversation()
    {
        _conversationExists = true;
        _conversationExpired = true;
        return this;
    }

    public AiChatScenario WithStopRequested()
    {
        _stopRequested = true;
        return this;
    }

    public AiChatScenario WithoutConnection()
    {
        _connectionExists = false;
        return this;
    }

    public AiChatScenario WithUnverifiedConnection()
    {
        _connectionUsable = false;
        return this;
    }

    public AiChatScenario WithUnreadableKey()
    {
        _unreadableKey = true;
        return this;
    }

    public AiChatScenario WithBudget(int budget, long used)
    {
        _budget = budget;
        _budgetUsed = used;
        return this;
    }

    public AiChatScenario WithPolicyDisabled()
    {
        _policyEnabled = false;
        return this;
    }

    public AiChatScenario WithPolicySuspended()
    {
        _policySuspended = true;
        return this;
    }

    public AiChatScenario WithProviderNotAllowed()
    {
        _providerAllowed = false;
        return this;
    }

    public AiChatScenario WithImpersonation()
    {
        _impersonating = true;
        return this;
    }

    public AiChatScenario WithReply(AiChatResponse response)
    {
        _adapter.Reply(response);
        return this;
    }

    public AiChatScenario WithProviderFailure(AiProviderErrorKind kind)
    {
        _adapter.Failure = kind;
        return this;
    }

    public AiChatScenario WithWriteCapability()
    {
        _capabilities.Add(AiChatFixture.WriteItem());
        return this;
    }

    public AiChatScenario WithPhotoCapability(int photos = 2)
    {
        _capabilities.Add(AiChatFixture.ShowPhotos(photos));
        return this;
    }

    public AiChatScenario WithWebSearch(Func<AiWebSearchAnswer>? outcome = null)
    {
        _capabilities.Add(AiChatFixture.SearchWeb());
        _adapter.SearchOutcome = outcome ?? _adapter.SearchOutcome;
        return this;
    }

    public AiChatScenario WithProviderWithoutWebSearch()
    {
        _adapter.SupportsWebSearch = false;
        return this;
    }

    public AiChatScenario WithReadingConfirmed()
    {
        _readingDecision = AiPolicyDecision.RequireConfirmation;
        return this;
    }

    public AiChatScenario WithAdapterThatIgnoresImages()
    {
        _adapter.SupportsToolImages = false;
        return this;
    }

    public AiChatScenario WithModelWithoutVision()
    {
        _adapter.RefusesImages = true;
        return this;
    }

    public AiChatScenario WithToolCallLimit(int maxCalls)
    {
        _limits.MaxToolCallsPerTurn = maxCalls;
        return this;
    }

    public AiChatScenario WithPromptRule(string rule)
    {
        _prompt.AddRule(rule);
        return this;
    }

    public async Task<Result<AiConversationResponse>> StartAsync(string? provider = null)
    {
        Build();
        return await Start().HandleAsync(new StartAiConversationCommand(_tenantId, provider), CancellationToken.None);
    }

    public async Task<Result<AiTurnResponse>> SendAsync(string text)
    {
        Build();
        return await Send().HandleAsync(new SendAiMessageCommand(_tenantId, ConversationId, text), CancellationToken.None);
    }

    public async Task<Result> StopAsync()
    {
        Build();
        return await new StopAiTurnCommandHandler(_host, _conversations, _turns, _unitOfWork, _clock)
            .HandleAsync(new StopAiTurnCommand(_tenantId, ConversationId), CancellationToken.None);
    }

    public async Task<Result<AiPagedResponse<AiConversationResponse>>> ListConversationsAsync(int page = 1, int pageSize = 20)
    {
        Build();
        return await new ListAiConversationsQueryHandler(_host, _conversations)
            .HandleAsync(new ListAiConversationsQuery(_tenantId, page, pageSize), CancellationToken.None);
    }

    public async Task<Result<AiPagedResponse<AiMessageResponse>>> ListMessagesAsync(DateTimeOffset? after = null)
    {
        Build();
        return await new ListAiMessagesQueryHandler(_host, _conversations)
            .HandleAsync(new ListAiMessagesQuery(_tenantId, ConversationId, after), CancellationToken.None);
    }

    public async Task<Result> DeleteAsync()
    {
        Build();
        return await new DeleteAiConversationCommandHandler(_host, _conversations)
            .HandleAsync(new DeleteAiConversationCommand(_tenantId, ConversationId), CancellationToken.None);
    }

    /// <summary>Creates the stored state of the scenario once: connection, policy, conversation and the tenant's usage.</summary>
    private void Build()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        _host.TenantId = _tenantId;
        _host.Rights = new AiMemberRights(CanRead: true, CanWrite: true, IsImpersonating: _impersonating);

        if (_connectionExists)
        {
            var connection = AiProviderConnection.Create(
                Guid.NewGuid(),
                _userId,
                AiProviderId.Anthropic,
                _unreadableKey ? "not-protected-by-this-host" : _protector.Protect("sk-ant-chat-1234"),
                "1234",
                "model-a",
                consentedAt: null).Value;
            if (_connectionUsable)
            {
                connection.GiveConsent(AiChatFixture.Now);
                connection.RecordTestResult(AiConnectionStatus.Connected, true, AiChatFixture.Now);
                connection.Activate();
            }

            if (_budget is { } limit)
            {
                connection.SetMonthlyBudget(limit);
            }

            _connections.Add(connection);
        }

        if (_budget is { } budget)
        {
            var usage = AiTokenUsage.Create(_userId, AiTokenUsage.MonthOf(AiChatFixture.Now)).Value;
            usage.Add(_budgetUsed);
            _connections.AddUsage(usage);
            _budget = budget;
        }

        var policy = TenantAiPolicy.Create(_tenantId);
        policy.SetEnabled(_policyEnabled);
        if (_policySuspended)
        {
            policy.Suspend(AiChatFixture.Now);
        }

        if (_providerAllowed)
        {
            policy.SetAllowedProviders([AiProviderId.Anthropic]);
        }

        policy.SetRule(AiChatFixture.Reading, AiEffectLevel.Read, _readingDecision, _ruleSet);
        policy.SetRule(AiChatFixture.Writing, AiEffectLevel.Validate, AiPolicyDecision.RequireConfirmation, _ruleSet);
        _policies.Add(policy);

        if (_conversationExists)
        {
            var owner = _conversationOfOtherUser ? Guid.NewGuid() : _userId;
            var startedAt = _conversationExpired ? AiChatFixture.Now.AddDays(-100) : AiChatFixture.Now;
            _conversation = AiConversation.Start(Guid.NewGuid(), owner, _tenantId, AiProviderId.Anthropic, "model-a", startedAt).Value;
            if (_stopRequested)
            {
                _conversation.RequestStop(AiChatFixture.Now);
            }

            _conversations.Add(_conversation);
        }
    }

    private AiToolExecutor Executor() => new(
        _host,
        new AiCapabilityRegistry(_capabilities),
        Providers(),
        _connections,
        _policies,
        _conversations,
        _actions,
        _audit,
        new NoMediator(),
        new RecordingAiChangeScrubber(),
        new UnavailableAiReviewer(),
        _ruleSet,
        _limits,
        _clock);

    private SendAiMessageCommandHandler Send() => new(
        _host,
        _conversations,
        _connections,
        _policies,
        _tenants,
        Providers(),
        _protector,
        [_adapter],
        Executor(),
        new AiCapabilityRegistry(_capabilities),
        _turns,
        _ruleSet,
        _limits,
        _prompt,
        _unitOfWork,
        _clock,
        _audit);

    private StartAiConversationCommandHandler Start() => new(_host, Providers(), _connections, _conversations, _clock);

    private AiProviderCatalog Providers() => new([AiBuiltInProviders.Anthropic, AiBuiltInProviders.ExternalMcp]);
}

/// <summary>Counts how often a capability ran, so that a refused or interrupted call can be shown not to execute.</summary>
public sealed class ExecutionCounter
{
    public int Count { get; private set; }

    public void Increment() => Count++;
}
