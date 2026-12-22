using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Application.Local.GetLocalAiStatus;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Testing.Host;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;
using Microsoft.Extensions.Time.Testing;

namespace Dif.Common.AiHarness.Tests.Application.Local;

/// <summary>Owns the options, the host and the status provider of the local status tests. Test classes only arrange a scenario and call one action.</summary>
public sealed class LocalAiStatusFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public LocalAiStatusScenario Local() => new();
}

/// <summary>A status provider that counts its calls and answers with a fixed observation.</summary>
public sealed class CountingLocalStatusProvider(LocalAiObservation observation) : ILocalAiStatusProvider
{
    public int Calls { get; private set; }

    public Task<LocalAiObservation> GetStatusAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(observation);
    }
}

public sealed class LocalAiStatusScenario
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly FakeTimeProvider _clock = new(LocalAiStatusFixture.Now);
    private readonly LocalAiModelOptions _options = new();
    private readonly FakeAiHostContext _host;
    private LocalAiObservation _observation = new(
        AiNames.LocalStates.Ready,
        ServiceReachable: true,
        ModelReady: true,
        ModelId: "local-model",
        ModelVersion: "1.0",
        Quantization: "q4",
        Engine: "engine",
        Provisional: false,
        CheckedAt: LocalAiStatusFixture.Now,
        Message: "The local assistant is ready.");
    private bool _useDefault;
    private CountingLocalStatusProvider? _provider;

    public LocalAiStatusScenario()
    {
        _host = new FakeAiHostContext(Guid.NewGuid(), _tenantId);
    }

    public Guid TenantId => _tenantId;

    public int ProbeCalls => _provider?.Calls ?? 0;

    public LocalAiStatusScenario Offered()
    {
        _options.Enabled = true;
        return this;
    }

    public LocalAiStatusScenario WithObservation(LocalAiObservation observation)
    {
        _observation = observation;
        return this;
    }

    public LocalAiStatusScenario WithUnavailableDefault()
    {
        _useDefault = true;
        return this;
    }

    public async Task<Result<LocalAiStatusResponse>> StatusAsync(Guid? tenantId = null)
    {
        var provider = _useDefault
            ? (ILocalAiStatusProvider)new UnavailableLocalAiStatusProvider(_clock)
            : _provider = new CountingLocalStatusProvider(_observation);
        return await new GetLocalAiStatusQueryHandler(_host, _options, provider, _clock)
            .HandleAsync(new GetLocalAiStatusQuery(tenantId ?? _tenantId), CancellationToken.None);
    }
}
