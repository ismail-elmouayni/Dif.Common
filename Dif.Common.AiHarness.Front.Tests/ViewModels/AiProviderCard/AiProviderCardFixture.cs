using System.Net;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiProviderCard;

/// <summary>Owns the provider card construction: the scripted routes of the Anthropic connection and the scenario that runs its actions.</summary>
public sealed class AiProviderCardFixture
{
    public const string Route = "/ai/connections/Anthropic";

    public AiProviderCardScenario CreateCard() => new();
}

/// <summary>The fluent scenario of one card: <c>With…</c> scripts the answers and the saved connection, <c>ActAsync</c> runs one action.</summary>
public sealed class AiProviderCardScenario
{
    private readonly AiScriptedHttp _http = new();
    private readonly AiKeyTexts _texts = new();
    private AiConnectionResponse? _initial;
    private AiConnectionResponse? _reloaded;
    private AiProviderCardViewModel? _card;

    public AiProviderCardViewModel Card => _card ??= Build();

    public IReadOnlyList<AiRecordedRequest> Requests => _http.Requests;

    /// <summary>How many times the card reported a change the host must know about.</summary>
    public int ConnectionChanges { get; private set; }

    public AiProviderCardScenario WithSavedConnection(AiConnectionResponse connection)
    {
        _initial = connection;
        return this;
    }

    /// <summary>The connection the host reads again after a change. Without it, the host could not read it.</summary>
    public AiProviderCardScenario WithReloadedConnection(AiConnectionResponse connection)
    {
        _reloaded = connection;
        return this;
    }

    public AiProviderCardScenario WithModels(string selectedModelId, params AiConnectionModelResponse[] models) =>
        Script(() => _http.Answer("GET", $"{AiProviderCardFixture.Route}/models", HttpStatusCode.OK, AiTestData.Models("Anthropic", selectedModelId, models)));

    public AiProviderCardScenario WithModelsNoAnswer() => Script(() => _http.NoAnswer("GET", $"{AiProviderCardFixture.Route}/models"));

    public AiProviderCardScenario WithSaveAnswer(HttpStatusCode status, object? body = null) =>
        Script(() => _http.Answer("PUT", AiProviderCardFixture.Route, status, body));

    public AiProviderCardScenario WithSaveNoAnswer() => Script(() => _http.NoAnswer("PUT", AiProviderCardFixture.Route));

    public AiProviderCardScenario WithRefreshAnswer(HttpStatusCode status, object? body = null) =>
        Script(() => _http.Answer("POST", $"{AiProviderCardFixture.Route}/models/refresh", status, body));

    public AiProviderCardScenario WithTestAnswer(HttpStatusCode status, object? body = null) =>
        Script(() => _http.Answer("POST", $"{AiProviderCardFixture.Route}/test", status, body));

    public AiProviderCardScenario WithTestNoAnswer() => Script(() => _http.NoAnswer("POST", $"{AiProviderCardFixture.Route}/test"));

    public AiProviderCardScenario WithActivateAnswer(HttpStatusCode status, object? body = null) =>
        Script(() => _http.Answer("POST", $"{AiProviderCardFixture.Route}/activate", status, body));

    public AiProviderCardScenario WithDeleteAnswer(HttpStatusCode status, object? body = null) =>
        Script(() => _http.Answer("DELETE", AiProviderCardFixture.Route, status, body));

    public AiProviderCardScenario WithDeleteNoAnswer() => Script(() => _http.NoAnswer("DELETE", AiProviderCardFixture.Route));

    public async Task<AiProviderCardScenario> ActAsync(Func<AiProviderCardViewModel, Task> action)
    {
        await action(Card);
        return this;
    }

    /// <summary>The key step with a key and the consent, ready to be saved.</summary>
    public AiProviderCardScenario WithTypedKey(string key, bool consent = true) => Act(card =>
    {
        card.OpenKey();
        card.OnKeyInput(key);
        card.Consent = consent;
    });

    /// <summary>The model step of a connected provider, with one model picked.</summary>
    public async Task<AiProviderCardScenario> WithPickedModelAsync(string modelId, AiConnectionResponse? connection = null)
    {
        await Card.SyncConnectionAsync(connection ?? AiTestData.Connection());
        await Card.OpenModelAsync();
        Card.PickModel(modelId);
        return this;
    }

    public AiProviderCardScenario Act(Action<AiProviderCardViewModel> action)
    {
        action(Card);
        return this;
    }

    private AiProviderCardScenario Script(Action script)
    {
        script();
        return this;
    }

    private AiProviderCardViewModel Build()
    {
        var client = new AiHarnessClient(_http.Http, new AiHarnessClientOptions());
        var card = new AiProviderCardViewModel(client, _texts, AiTestData.AnthropicInfo(), _initial);
        card.ConnectionChanged += () =>
        {
            ConnectionChanges++;
            return _reloaded is null ? Task.CompletedTask : card.SyncConnectionAsync(_reloaded);
        };
        return card;
    }
}
