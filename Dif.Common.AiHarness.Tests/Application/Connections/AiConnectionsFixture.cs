using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Connections;
using Dif.Common.AiHarness.Application.Connections.DeleteAiConnection;
using Dif.Common.AiHarness.Application.Connections.GetAiProviders;
using Dif.Common.AiHarness.Application.Connections.ListAiConnectionModels;
using Dif.Common.AiHarness.Application.Connections.ListAiConnections;
using Dif.Common.AiHarness.Application.Connections.ListAiModels;
using Dif.Common.AiHarness.Application.Connections.RefreshAiConnectionModels;
using Dif.Common.AiHarness.Application.Connections.SaveAiConnection;
using Dif.Common.AiHarness.Application.Connections.SetActiveAiConnection;
using Dif.Common.AiHarness.Application.Connections.TestAiConnection;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Testing.Host;
using Dif.Common.AiHarness.Testing.Stores;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;
using FluentResults;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Dif.Common.AiHarness.Tests.Application.Connections;

/// <summary>Owns the stores, the provider adapter and the handlers of the connection tests. Test classes only arrange a scenario and call one action.</summary>
public sealed class AiConnectionsFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public AiConnectionsScenario Connections() => new();
}

/// <summary>A provider adapter whose answers are scripted by the scenario. It records the key it received, to check that the key is only used for the call.</summary>
public sealed class ScriptedProviderAdapter(AiProviderId provider) : IAiProviderAdapter
{
    public AiProviderId Provider { get; } = provider;

    public IReadOnlyList<string> Models { get; set; } = [];

    public AiProviderErrorKind? ListFailure { get; set; }

    /// <summary>The diagnostic a failing provider attaches to its error (a provider may echo the key in it).</summary>
    public string ListDiagnostic { get; set; } = "HTTP status ignored in tests";

    public bool CallsTool { get; set; } = true;

    public int ListCalls { get; private set; }

    public int CompleteCalls { get; private set; }

    public string? LastApiKey { get; private set; }

    public Task<IReadOnlyList<string>> ListModelIdsAsync(string? apiKey, CancellationToken cancellationToken)
    {
        ListCalls++;
        LastApiKey = apiKey;
        if (ListFailure is { } kind)
        {
            throw new AiProviderException(kind, diagnostic: ListDiagnostic);
        }

        return Task.FromResult(Models);
    }

    public Task<AiChatResponse> CompleteAsync(string? apiKey, AiChatRequest request, CancellationToken cancellationToken)
    {
        CompleteCalls++;
        LastApiKey = apiKey;
        AiPart part = CallsTool
            ? new AiToolCallPart("call-1", "ping", new JsonObject { ["value"] = "ok" }.ToJsonString())
            : new AiTextPart("hello");
        return Task.FromResult(new AiChatResponse([part], AiUsage.None));
    }
}

/// <summary>A unit of work that counts the saves of a read-only use case. Transactions are not used by these tests.</summary>
public sealed class CountingUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }

    public bool IsActive => false;

    public Task<IAtomicTransaction> BeginAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Transactions are not used by the connection tests.");

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Saves++;
        return Task.CompletedTask;
    }
}

public sealed class AiConnectionsScenario
{
    private const string _storedKey = "sk-ant-stored-1234";
    private readonly Guid _userId = Guid.NewGuid();
    private readonly FakeTimeProvider _clock = new(AiConnectionsFixture.Now);
    private readonly InMemoryAiConnectionStore _store = new();
    private readonly InMemoryAiSecretProtector _protector = new();
    private readonly ScriptedProviderAdapter _anthropic = new(AiProviderId.Anthropic);
    private readonly CountingUnitOfWork _unitOfWork = new();
    private readonly AiModelCatalogOptions _catalogOptions = new();
    private readonly FakeAiHostContext _host;
    private readonly List<string> _listedModels = ["model-a", "model-b"];

    public AiConnectionsScenario()
    {
        _host = new FakeAiHostContext(_userId, tenantId: null);
        _anthropic.Models = _listedModels;
    }

    public Guid UserId => _userId;

    public InMemoryAiConnectionStore Store => _store;

    public InMemoryAiSecretProtector Protector => _protector;

    public ScriptedProviderAdapter Adapter => _anthropic;

    public int UnitOfWorkSaves => _unitOfWork.Saves;

    public AiConnectionsScenario WithModels(params string[] modelIds)
    {
        _listedModels.Clear();
        _listedModels.AddRange(modelIds);
        return this;
    }

    public AiConnectionsScenario WithListingFailure(AiProviderErrorKind kind)
    {
        _anthropic.ListFailure = kind;
        return this;
    }

    public AiConnectionsScenario WithListingDiagnostic(string diagnostic)
    {
        _anthropic.ListDiagnostic = diagnostic;
        return this;
    }

    public AiConnectionsScenario WithModelsNotCallingTools()
    {
        _anthropic.CallsTool = false;
        return this;
    }

    public AiConnectionsScenario WithDeniedModel(string modelId)
    {
        _catalogOptions.Models.Add(new AiCatalogEntry { Provider = "Anthropic", ModelId = modelId, SupportsToolCalling = false });
        return this;
    }

    /// <summary>A connection of the caller with the stored key, already listed. Verified with the model when <paramref name="verified"/> is set.</summary>
    public AiConnectionsScenario WithStoredConnection(bool consented = true, bool verified = false, bool listed = true, string? keyCiphertext = null)
    {
        var connection = AiProviderConnection.Create(
            Guid.NewGuid(),
            _userId,
            AiProviderId.Anthropic,
            keyCiphertext ?? _protector.Protect(_storedKey),
            AiProviderConnection.KeyHintOf(_storedKey).Value,
            "model-a",
            consentedAt: null).Value;
        if (consented)
        {
            connection.GiveConsent(AiConnectionsFixture.Now);
        }

        if (listed)
        {
            connection.ReplaceListedModels(_listedModels, AiConnectionsFixture.Now);
        }

        if (verified)
        {
            connection.RecordModelProbe("model-a", supportsTools: true, AiConnectionsFixture.Now);
        }

        _store.Add(connection);
        return this;
    }

    /// <summary>The stored key of the caller can no longer be unprotected (rotated protection key).</summary>
    public AiConnectionsScenario WithUnreadableStoredKey() => WithStoredConnection(keyCiphertext: "not-protected-by-this-host");

    /// <summary>A connection of another user: no action of the caller may read or change it.</summary>
    public AiConnectionsScenario WithConnectionOfAnotherUser()
    {
        var other = AiProviderConnection.Create(Guid.NewGuid(), Guid.NewGuid(), AiProviderId.Anthropic, _protector.Protect(_storedKey), "1234", "model-a", null).Value;
        _store.Add(other);
        return this;
    }

    public async Task<Result<IReadOnlyList<AiConnectionResponse>>> ListAsync() =>
        await new ListAiConnectionsQueryHandler(_host, _store, _clock).HandleAsync(new ListAiConnectionsQuery(), CancellationToken.None);

    public async Task<Result<AiConnectionResponse>> SaveAsync(SaveAiConnectionCommand command) =>
        await Save().HandleAsync(command, CancellationToken.None);

    public async Task<Result<AiConnectionTestResponse>> TestAsync(AiProviderId provider, string? modelId = null) =>
        await new TestAiConnectionCommandHandler(_host, _store, Adapters(), Listing(), _protector, _clock, NullLogger<TestAiConnectionCommandHandler>.Instance)
            .HandleAsync(new TestAiConnectionCommand(provider, modelId), CancellationToken.None);

    public async Task<Result<AiConnectionModelsResponse>> ListModelsAsync(AiProviderId provider) =>
        await new ListAiConnectionModelsQueryHandler(_host, _store, Listing(), Catalog(), _unitOfWork)
            .HandleAsync(new ListAiConnectionModelsQuery(provider), CancellationToken.None);

    public async Task<Result<AiConnectionModelsResponse>> RefreshModelsAsync(AiProviderId provider) =>
        await new RefreshAiConnectionModelsCommandHandler(_host, _store, Listing(), Catalog())
            .HandleAsync(new RefreshAiConnectionModelsCommand(provider), CancellationToken.None);

    public async Task<Result<IReadOnlyList<AiModelResponse>>> ListCatalogAsync() =>
        await new ListAiModelsQueryHandler(Catalog(), Providers()).HandleAsync(new ListAiModelsQuery(), CancellationToken.None);

    public async Task<Result<IReadOnlyList<AiProviderOnboardingResponse>>> OnboardingAsync() =>
        await new GetAiProvidersQueryHandler(new AiProviderOnboardingCatalog()).HandleAsync(new GetAiProvidersQuery(), CancellationToken.None);

    public async Task<Result<AiConnectionResponse>> ActivateAsync(AiProviderId provider) =>
        await new SetActiveAiConnectionCommandHandler(_host, _store, _clock).HandleAsync(new SetActiveAiConnectionCommand(provider), CancellationToken.None);

    public async Task<Result> DeleteAsync(AiProviderId provider) =>
        await new DeleteAiConnectionCommandHandler(_host, _store).HandleAsync(new DeleteAiConnectionCommand(provider), CancellationToken.None);

    private SaveAiConnectionCommandHandler Save() =>
        new(_host, Providers(), Catalog(), _store, Listing(), _protector, _clock);

    private AiModelListing Listing() =>
        new(Adapters(), Catalog(), _protector, _clock, NullLogger<AiModelListing>.Instance);

    private IEnumerable<IAiProviderAdapter> Adapters() => [_anthropic];

    private AiModelCatalog Catalog() => new(_catalogOptions);

    private AiProviderCatalog Providers() => new(
    [
        AiBuiltInProviders.Anthropic,
        AiBuiltInProviders.ExternalMcp,
    ]);
}
