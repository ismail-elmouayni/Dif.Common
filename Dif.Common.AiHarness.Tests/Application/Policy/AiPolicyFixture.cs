using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Policy;
using Dif.Common.AiHarness.Application.Policy.GetAiPolicy;
using Dif.Common.AiHarness.Application.Policy.GetAiTenantStatus;
using Dif.Common.AiHarness.Application.Policy.ResumeAi;
using Dif.Common.AiHarness.Application.Policy.SuspendAi;
using Dif.Common.AiHarness.Application.Policy.UpdateAiPolicy;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Testing.Host;
using Dif.Common.AiHarness.Testing.Stores;
using Dif.Common.AiHarness.Tests.Application.Chat;
using Dif.Common.AiHarness.Tests.Application.Connections;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;
using Microsoft.Extensions.Time.Testing;

namespace Dif.Common.AiHarness.Tests.Application.Policy;

/// <summary>Owns the policy stores, the host, the directory and the registry of the policy tests. Test classes only arrange a scenario and call one action.</summary>
public sealed class AiPolicyFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public AiPolicyScenario Policy() => new();
}

public sealed class AiPolicyScenario
{
    private static readonly AiProviderId _localProvider = new("LocalCompta");
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly FakeTimeProvider _clock = new(AiPolicyFixture.Now);
    private readonly FakeAiHostContext _host;
    private readonly FakeAiTenantDirectory _tenants = new();
    private readonly InMemoryAiPolicyStore _policies = new();
    private readonly InMemoryAiAuditStore _audit = new();
    private readonly CountingUnitOfWork _unitOfWork = new();
    private readonly AiPolicyRuleSet _ruleSet = AiPolicyRuleSet.Default;
    private readonly LocalAiModelOptions _local = new();
    private bool _administrator;
    private bool _readOnly;
    private bool _withPolicy;
    private bool _suspended;
    private bool _built;

    public AiPolicyScenario()
    {
        _host = new FakeAiHostContext(Guid.NewGuid(), _tenantId);
    }

    public Guid TenantId => _tenantId;

    public InMemoryAiAuditStore Audit => _audit;

    public int UnitOfWorkSaves => _unitOfWork.Saves;

    public AiPolicyScenario AsAdministrator()
    {
        _administrator = true;
        return this;
    }

    public AiPolicyScenario WithReadOnlyMember()
    {
        _readOnly = true;
        return this;
    }

    public AiPolicyScenario WithPolicy()
    {
        _withPolicy = true;
        return this;
    }

    public AiPolicyScenario WithSuspendedPolicy()
    {
        _withPolicy = true;
        _suspended = true;
        return this;
    }

    public AiPolicyScenario WithLocalOffered()
    {
        _local.Enabled = true;
        return this;
    }

    public async Task<TenantAiPolicy?> StoredAsync() =>
        await _policies.FindAsync(_tenantId, CancellationToken.None);

    public async Task<Result<AiPolicyResponse>> GetAsync(Guid? tenantId = null)
    {
        Build();
        return await new GetAiPolicyQueryHandler(_host, _tenants, _policies, Registry())
            .HandleAsync(new GetAiPolicyQuery(tenantId ?? _tenantId), CancellationToken.None);
    }

    public async Task<Result<AiPolicyResponse>> UpdateAsync(UpdateAiPolicyCommand command)
    {
        Build();
        return await new UpdateAiPolicyCommandHandler(_host, _tenants, _policies, Registry(), Providers(), _audit, _unitOfWork, _ruleSet, _local)
            .HandleAsync(command, CancellationToken.None);
    }

    public async Task<Result<AiPolicyResponse>> SuspendAsync(Guid? tenantId = null)
    {
        Build();
        return await new SuspendAiCommandHandler(_host, _tenants, _policies, Registry(), _audit, _clock, _unitOfWork)
            .HandleAsync(new SuspendAiCommand(tenantId ?? _tenantId), CancellationToken.None);
    }

    public async Task<Result<AiPolicyResponse>> ResumeAsync()
    {
        Build();
        return await new ResumeAiCommandHandler(_host, _tenants, _policies, Registry(), _audit, _unitOfWork)
            .HandleAsync(new ResumeAiCommand(_tenantId), CancellationToken.None);
    }

    public async Task<Result<AiTenantStatusResponse>> StatusAsync(Guid? tenantId = null)
    {
        Build();
        return await new GetAiTenantStatusQueryHandler(_host, _policies, Registry())
            .HandleAsync(new GetAiTenantStatusQuery(tenantId ?? _tenantId), CancellationToken.None);
    }

    private void Build()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        _host.TenantId = _tenantId;
        _host.Rights = new AiMemberRights(CanRead: true, CanWrite: !_readOnly, IsImpersonating: false);
        _tenants.Add("subject-1", _tenantId, "Test Company", _administrator);

        if (_withPolicy)
        {
            var policy = TenantAiPolicy.Create(_tenantId);
            policy.SetEnabled(true);
            policy.SetAllowedProviders([AiProviderId.Anthropic]);
            policy.SetRule(AiChatFixture.Reading, AiEffectLevel.Read, AiPolicyDecision.Allowed, _ruleSet);
            policy.SetRule(AiChatFixture.Writing, AiEffectLevel.Validate, AiPolicyDecision.RequireConfirmation, _ruleSet);
            if (_suspended)
            {
                policy.Suspend(AiPolicyFixture.Now);
            }

            _policies.Add(policy);
        }
    }

    private AiCapabilityRegistry Registry() => new([AiChatFixture.ReadItems(() => { }), AiChatFixture.WriteItem()]);

    private AiProviderCatalog Providers() => new(
    [
        AiBuiltInProviders.Anthropic,
        AiBuiltInProviders.ExternalMcp,
        new AiProviderDescriptor(_localProvider, "Local assistant", AiProviderAuthMode.PlatformManaged),
    ]);
}
