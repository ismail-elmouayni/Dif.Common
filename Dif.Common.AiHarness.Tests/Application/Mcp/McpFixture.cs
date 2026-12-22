using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Mcp.CallMcpTool;
using Dif.Common.AiHarness.Application.Mcp.GetMcpConsent;
using Dif.Common.AiHarness.Application.Mcp.GetMcpServerInfo;
using Dif.Common.AiHarness.Application.Mcp.GrantMcpConnection;
using Dif.Common.AiHarness.Application.Mcp.ListMcpConnections;
using Dif.Common.AiHarness.Application.Mcp.ListMcpTools;
using Dif.Common.AiHarness.Application.Mcp.ListUnavailableCapabilities;
using Dif.Common.AiHarness.Application.Mcp.RegisterMcpClient;
using Dif.Common.AiHarness.Application.Mcp.RevokeMcpConnection;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Testing.Host;
using Dif.Common.AiHarness.Testing.Stores;
using Dif.Common.AiHarness.Tests.Application.Chat;
using Dif.Common.AiHarness.Tests.Application.Connections;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;
using Microsoft.Extensions.Time.Testing;

namespace Dif.Common.AiHarness.Tests.Application.Mcp;

/// <summary>Owns the stores, the host, the authorization server, the executor and the identity of the external-client tests. Test classes arrange and act only.</summary>
public sealed class McpFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    public const string Subject = "subject-1";
    public const string ClientId = "client-1";

    public McpScenario Mcp() => new();
}

/// <summary>A rate limiter answering a fixed decision for the tests.</summary>
public sealed class FixedMcpRateLimiter : IMcpRateLimiter
{
    public TimeSpan? Delay { get; set; }

    public TimeSpan? TryAcquire(Guid connectionId, Guid userId) => Delay;
}

public sealed class McpScenario
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _connectionId = Guid.NewGuid();
    private readonly FakeTimeProvider _clock = new(McpFixture.Now);
    private readonly FakeAiHostContext _host;
    private readonly FakeAiMembership _membership = new();
    private readonly FakeAiTenantDirectory _tenants = new();
    private readonly FakeAiScreenUrls _screens = new();
    private readonly InMemoryAiMcpAuthorizationServer _server;
    private readonly InMemoryAiMcpConnectionStore _connections = new();
    private readonly InMemoryAiPolicyStore _policies = new();
    private readonly InMemoryAiAuditStore _audit = new();
    private readonly InMemoryAiConnectionStore _keyed = new();
    private readonly InMemoryAiConversationStore _conversations = new();
    private readonly InMemoryAiActionStore _actions = new();
    private readonly InMemoryAiUnitOfWork _unitOfWork = new();
    private readonly FixedMcpRateLimiter _limiter = new();
    private readonly AiPolicyRuleSet _ruleSet = AiPolicyRuleSet.Default;
    private readonly AiMcpOptions _options = new() { Enabled = true, PublicBaseUrl = "https://mcp.example.test", WebBaseUrl = "https://app.example.test" };
    private readonly ExecutionCounter _executions = new();
    private readonly List<AiCapability> _capabilities = [];
    private readonly McpCallIdentity _identity = new();
    private readonly RecordingAiMcpCallObserver _observer = new();
    private bool _member = true;
    private bool _withConnection = true;
    private bool _admin;
    private bool _readOnlyRights;
    private bool _gatesOpen = true;
    private bool _revoked;
    private bool _revokedByMemberRemoval;
    private bool _expired;
    private string[] _scopes = [AiMcpScopes.Read, AiMcpScopes.Write];
    private bool _built;
    private AiMcpConnection? _connection;

    public McpScenario()
    {
        _host = new FakeAiHostContext(_userId, tenantId: null);
        _server = new InMemoryAiMcpAuthorizationServer(_clock);
        _capabilities.Add(AiChatFixture.ReadItems(() => _executions.Increment()));
        _capabilities.Add(AiChatFixture.WriteItem());
    }

    public Guid UserId => _userId;

    public Guid TenantId => _tenantId;

    public Guid ConnectionId => _connectionId;

    public InMemoryAiMcpConnectionStore Connections => _connections;

    public InMemoryAiAuditStore Audit => _audit;

    public InMemoryAiMcpAuthorizationServer Server => _server;

    public FixedMcpRateLimiter Limiter => _limiter;

    public RecordingAiMcpCallObserver Observer => _observer;

    public FakeAiMembership Membership => _membership;

    public FakeAiTenantDirectory Tenants => _tenants;

    public int Executions => _executions.Count;

    public int UnitOfWorkSaves => _unitOfWork.SaveCount;

    public AiMcpConnection? Connection => _connection;

    public FakeTimeProvider Clock => _clock;

    /// <summary>Runs the token guard of the external connection for the identity subject (the token endpoint's check).</summary>
    public async Task<bool> CheckGrantAsync(Guid? connectionId = null, string subject = McpFixture.Subject)
    {
        Build();
        var guard = new AiMcpTokenGuard(_connections, _membership, _unitOfWork, _clock);
        return await guard.CheckGrantAsync(connectionId ?? _connectionId, subject, CancellationToken.None);
    }

    public McpScenario WithoutConnection()
    {
        _withConnection = false;
        return this;
    }

    public McpScenario WithoutMembership()
    {
        _member = false;
        return this;
    }

    public McpScenario AsAdministrator()
    {
        _admin = true;
        return this;
    }

    public McpScenario WithReadOnlyRights()
    {
        _readOnlyRights = true;
        return this;
    }

    public McpScenario WithGatesClosed()
    {
        _gatesOpen = false;
        return this;
    }

    public McpScenario WithReadScopeOnly()
    {
        _scopes = [AiMcpScopes.Read];
        return this;
    }

    public McpScenario WithRevokedConnection()
    {
        _revoked = true;
        return this;
    }

    public McpScenario WithConnectionRevokedByMemberRemoval()
    {
        _revoked = true;
        _revokedByMemberRemoval = true;
        return this;
    }

    public McpScenario WithExpiredConnection()
    {
        _expired = true;
        return this;
    }

    public McpScenario WithRateLimit(TimeSpan delay)
    {
        _limiter.Delay = delay;
        return this;
    }

    public McpScenario WithInformationTool()
    {
        _capabilities.Add(new AiCapability(
            McpToolNames.InformationTool,
            "Lists the capabilities that are not available.",
            AiSchema.ForObject(),
            new AiCapabilityFamily("Information"),
            AiEffectLevel.Read,
            AiRequiredRight.Read,
            _ => Task.FromResult(Result.Ok<object>(new { }))));
        return this;
    }

    public async Task<Result<McpServerInfoResponse>> ServerInfoAsync() =>
        await new GetMcpServerInfoQueryHandler(_options).HandleAsync(new GetMcpServerInfoQuery(), CancellationToken.None);

    public async Task<Result<RegisteredMcpClient>> RegisterAsync(string name, params string[] redirectUris)
    {
        Build();
        return await new RegisterMcpClientCommandHandler(_server, _options)
            .HandleAsync(new RegisterMcpClientCommand(name, redirectUris), CancellationToken.None);
    }

    public async Task<Result<McpConsentView>> ConsentAsync(string clientId)
    {
        Build();
        return await new GetMcpConsentQueryHandler(Flow())
            .HandleAsync(new GetMcpConsentQuery(clientId, McpFixture.Subject, [AiMcpScopes.Read]), CancellationToken.None);
    }

    public async Task<Result<GrantedMcpConnection>> GrantAsync(string clientId, params string[] scopes)
    {
        Build();
        return await new GrantMcpConnectionCommandHandler(_host, Flow())
            .HandleAsync(new GrantMcpConnectionCommand(_tenantId, clientId, scopes.Length == 0 ? [AiMcpScopes.Read] : scopes), CancellationToken.None);
    }

    public async Task<Result<AiPagedResponse<McpConnectionResponse>>> ListConnectionsAsync(Guid? tenantId = null)
    {
        Build();
        return await new ListMcpConnectionsQueryHandler(_host, _tenants, _connections, _policies, _options, _clock)
            .HandleAsync(new ListMcpConnectionsQuery(tenantId), CancellationToken.None);
    }

    public async Task<Result> RevokeAsync(Guid? connectionId = null)
    {
        Build();
        return await new RevokeMcpConnectionCommandHandler(_host, _connections, _server, _audit, _clock)
            .HandleAsync(new RevokeMcpConnectionCommand(connectionId ?? _connectionId), CancellationToken.None);
    }

    public async Task<Result<IReadOnlyList<McpToolDescriptor>>> ListToolsAsync()
    {
        Build();
        return await new ListMcpToolsQueryHandler(_host, _identity, _policies, Registry(), _ruleSet, _options)
            .HandleAsync(new ListMcpToolsQuery(), CancellationToken.None);
    }

    public async Task<Result<IReadOnlyList<McpToolRefusal>>> UnavailableAsync()
    {
        Build();
        return await new ListUnavailableCapabilitiesQueryHandler(_host, _identity, _policies, Registry(), _ruleSet, Refusals())
            .HandleAsync(new ListUnavailableCapabilitiesQuery(_tenantId), CancellationToken.None);
    }

    public async Task<Result<McpToolOutcome>> CallAsync(string toolName, string argumentsJson = "{}")
    {
        Build();
        return await Call().HandleAsync(new CallMcpToolCommand(toolName, argumentsJson), CancellationToken.None);
    }

    /// <summary>Creates the stored state once: the policy, the membership, the connection and the established identity of the call.</summary>
    public void Prepare() => Build();

    private void Build()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        _host.TenantId = _tenantId;
        _tenants.Add(McpFixture.Subject, _tenantId, "Test Company", _admin);
        if (_member)
        {
            _membership.Grant(McpFixture.Subject, _tenantId, new AiMemberRights(CanRead: true, CanWrite: !_readOnlyRights, IsImpersonating: false));
        }

        var policy = TenantAiPolicy.Create(_tenantId);
        policy.SetEnabled(true);
        policy.SetExternalMcpAccess(_gatesOpen);
        policy.SetRule(AiChatFixture.Reading, AiEffectLevel.Read, AiPolicyDecision.Allowed, _ruleSet);
        policy.SetRule(AiChatFixture.Writing, AiEffectLevel.Validate, AiPolicyDecision.RequireConfirmation, _ruleSet);
        _policies.Add(policy);

        _connection = AiMcpConnection.Grant(_connectionId, _userId, _tenantId, McpFixture.ClientId, "Client One", _scopes, "auth-1", McpFixture.Now).Value;
        if (!_withConnection)
        {
            _connection = null;
        }
        if (_revoked && _connection is not null)
        {
            _connection.Revoke(_revokedByMemberRemoval ? AiMcpRevocationReason.MemberRemoved : AiMcpRevocationReason.User, McpFixture.Now);
        }

        if (_expired && _connection is not null)
        {
            _clock.Advance(TimeSpan.FromDays(AiMcpConnection.LifetimeDays + 1));
        }

        if (_connection is not null)
        {
            _connections.Add(_connection);
        }
        _identity.Establish(_userId, McpFixture.Subject, _tenantId, _connectionId, "Client One", _scopes);
    }

    private AiCapabilityRegistry Registry() => new(_capabilities);

    private AiMcpConsentFlow Flow() => new(_server, _membership, _tenants, _connections, _audit, _clock);

    private McpToolRefusalFactory Refusals() => new(_screens);

    private CallMcpToolCommandHandler Call() => new(
        _host,
        _identity,
        _membership,
        Executor(),
        Registry(),
        Refusals(),
        _limiter,
        _connections,
        _audit,
        _options,
        _unitOfWork,
        _clock,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<CallMcpToolCommandHandler>.Instance,
        _observer);

    private AiToolExecutor Executor() => new(
        _host,
        Registry(),
        new AiProviderCatalog([AiBuiltInProviders.Anthropic, AiBuiltInProviders.ExternalMcp]),
        _keyed,
        _policies,
        _conversations,
        _actions,
        _audit,
        new NoMediator(),
        new RecordingAiChangeScrubber(),
        new UnavailableAiReviewer(),
        _ruleSet,
        new AiLimitsOptions(),
        _clock,
        _connections,
        _options);

}

/// <summary>Keeps every MCP call measurement, in order, for the observer tests.</summary>
public sealed class RecordingAiMcpCallObserver : IAiMcpCallObserver
{
    public List<AiMcpCallMeasurement> Measurements { get; } = [];

    public void CallCompleted(AiMcpCallMeasurement measurement) => Measurements.Add(measurement);
}
