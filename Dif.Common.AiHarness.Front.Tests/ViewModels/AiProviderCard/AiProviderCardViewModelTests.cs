using System.Net;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiProviderCard;

/// <summary>The provider card: the wizard steps, the key entry and its clearing, the model list, the test, the activation and the deletion.</summary>
public sealed class AiProviderCardViewModelTests
{
    private const string _validKey = "sk-ant-api03-secret";

    private readonly AiProviderCardFixture _fixture = new();

    [Fact]
    public async Task SyncConnectionAsync_WhenNoConnection_ShouldStartAtKeyStepWithoutConsent()
    {
        var scenario = await _fixture.CreateCard().ActAsync(card => card.SyncConnectionAsync(null));

        Assert.Multiple(
            () => Assert.Equal(1, scenario.Card.Step),
            () => Assert.False(scenario.Card.Consent),
            () => Assert.Equal("provider.state.notConfigured", scenario.Card.StateLabel),
            () => Assert.Equal("provider.toggle.connect", scenario.Card.ToggleLabel),
            () => Assert.Equal("provider.summary.none", scenario.Card.SummaryText));
    }

    [Fact]
    public void Constructor_WhenConnectionRevoked_ShouldStartAtKeyStepWithConsentKept()
    {
        var scenario = _fixture.CreateCard().WithSavedConnection(AiTestData.Connection(status: "Revoked"));

        Assert.Multiple(
            () => Assert.Equal(2, scenario.Card.Step),
            () => Assert.True(scenario.Card.Consent));
    }

    [Fact]
    public async Task SyncConnectionAsync_WhenConnected_ShouldShowSummaryWithKeyHintOnly()
    {
        var connection = AiTestData.Connection(keyHint: "9876");
        var scenario = _fixture.CreateCard()
            .WithSavedConnection(connection)
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible", "Claude petit"));

        await scenario.ActAsync(card => card.SyncConnectionAsync(connection));

        Assert.Multiple(
            () => Assert.Equal(4, scenario.Card.Step),
            () => Assert.Equal("provider.state.connected", scenario.Card.StateLabel),
            () => Assert.Equal("provider.summary.connected|Claude petit|9876", scenario.Card.SummaryText),
            () => Assert.Equal("provider.toggle.manage", scenario.Card.ToggleLabel));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenKeyIsBlank_ShouldReportKeyErrorAndSendNothing()
    {
        var scenario = _fixture.CreateCard();
        scenario.Card.OnKeyInput("   ");

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal("provider.key.empty", scenario.Card.KeyError),
            () => Assert.Empty(scenario.Requests));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenConsentIsMissing_ShouldReturnToConsentStepAndSendNothing()
    {
        var scenario = _fixture.CreateCard().WithSavedConnection(AiTestData.Connection(status: "NotConfigured", consented: false));
        scenario.Card.OnKeyInput(_validKey);

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal("provider.consent.error", scenario.Card.ConsentError),
            () => Assert.Equal(1, scenario.Card.Step),
            () => Assert.Empty(scenario.Requests));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenAccepted_ShouldClearTheKeyAndMoveToModelStep()
    {
        var scenario = _fixture.CreateCard()
            .WithSaveAnswer(HttpStatusCode.OK, AiTestData.Connection(status: "Connecting"))
            .WithModels("claude-small", AiTestData.Model("claude-small", "NotTested"));
        scenario.Card.GoToKeyStep();
        scenario.Card.Consent = true;
        scenario.Card.OnKeyInput(_validKey);

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Contains(_validKey, scenario.Requests.Single(request => request.Method == "PUT").Body!),
            () => Assert.Equal(string.Empty, scenario.Card.ApiKey),
            () => Assert.False(scenario.Card.ShowKey),
            () => Assert.Equal(3, scenario.Card.Step),
            () => Assert.Equal("provider.key.saved", scenario.Card.Notice),
            () => Assert.Equal(1, scenario.ConnectionChanges),
            () => Assert.NotNull(scenario.Card.Models));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenRejectedWithFieldError_ShouldShowFieldErrorAndKeepTheKeyForRetry()
    {
        var scenario = _fixture.CreateCard()
            .WithSaveAnswer(HttpStatusCode.BadRequest, new { message = "La clé est refusée.", errors = new Dictionary<string, string[]> { ["apiKey"] = ["Clé invalide."] } });
        scenario.Card.GoToKeyStep();
        scenario.Card.Consent = true;
        scenario.Card.OnKeyInput(_validKey);

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal("Clé invalide.", scenario.Card.KeyError),
            () => Assert.Equal("La clé est refusée.", scenario.Card.FormError),
            () => Assert.Equal(_validKey, scenario.Card.ApiKey),
            () => Assert.Equal(2, scenario.Card.Step),
            () => Assert.Equal(0, scenario.ConnectionChanges));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenServerRefusesConsent_ShouldReturnToConsentStepAndKeepTheKey()
    {
        var scenario = _fixture.CreateCard()
            .WithSaveAnswer(HttpStatusCode.BadRequest, new { errors = new Dictionary<string, string[]> { ["acceptDataSharing"] = ["Accord requis."] } });
        scenario.Card.GoToKeyStep();
        scenario.Card.Consent = true;
        scenario.Card.OnKeyInput(_validKey);

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal("Accord requis.", scenario.Card.ConsentError),
            () => Assert.Equal(1, scenario.Card.Step),
            () => Assert.Equal(_validKey, scenario.Card.ApiKey));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenNoAnswer_ShouldShowUnavailableAndKeepTheKeyForRetry()
    {
        var scenario = _fixture.CreateCard().WithSaveNoAnswer();
        scenario.Card.GoToKeyStep();
        scenario.Card.Consent = true;
        scenario.Card.OnKeyInput(_validKey);

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal("common.unavailable", scenario.Card.FormError),
            () => Assert.Equal(_validKey, scenario.Card.ApiKey),
            () => Assert.False(scenario.Card.Busy));
    }

    [Fact]
    public void OnKeyInput_WhenPrefixDiffers_ShouldWarnWithoutBlockingAndTrimTheKey()
    {
        var scenario = _fixture.CreateCard();

        scenario.ActAsync(card => card.OnKeyInput("  xyz-secret  "));

        Assert.Multiple(
            () => Assert.True(scenario.Card.KeyWarning),
            () => Assert.Equal("xyz-secret", scenario.Card.ApiKey));
    }

    [Fact]
    public void OnKeyInput_WhenPrefixMatches_ShouldNotWarn()
    {
        var scenario = _fixture.CreateCard();

        scenario.ActAsync(card => card.OnKeyInput(_validKey));

        Assert.False(scenario.Card.KeyWarning);
    }

    [Fact]
    public async Task SyncConnectionAsync_WhenModelsLoad_ShouldPickTheSelectedModelAndAllowActivation()
    {
        var scenario = _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-big", "Incompatible"), AiTestData.Model("claude-small", "Compatible"));

        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection(status: "ModelUnavailable")));

        Assert.Multiple(
            () => Assert.Equal("claude-small", scenario.Card.PickedModelId),
            () => Assert.True(scenario.Card.CanActivatePicked),
            () => Assert.Null(scenario.Card.ActivateHint),
            () => Assert.Equal("claude-small", scenario.Card.RecommendedId));
    }

    [Fact]
    public async Task SyncConnectionAsync_WhenModelsAreListed_ShouldPutCompatibleFirst()
    {
        var scenario = _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("a", "Incompatible"), AiTestData.Model("b", "NotTested"), AiTestData.Model("c", "Compatible"));

        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection()));

        Assert.Equal(new[] { "c", "b", "a" }, scenario.Card.OrderedModels.Select(model => model.Id).ToArray());
    }

    [Fact]
    public async Task SyncConnectionAsync_WhenModelsFail_ShouldReportTheModelsError()
    {
        var scenario = _fixture.CreateCard().WithModelsNoAnswer();

        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection()));

        Assert.Multiple(
            () => Assert.Equal("provider.models.unavailable", scenario.Card.ModelsError),
            () => Assert.False(scenario.Card.ModelsLoading));
    }

    [Fact]
    public async Task ActivateHint_WhenPickedModelIsIncompatible_ShouldAskForACompatibleModel()
    {
        var scenario = _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-big", "Incompatible"), AiTestData.Model("claude-small", "Compatible"));
        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection()));

        scenario.Card.PickModel("claude-big");

        Assert.Multiple(
            () => Assert.Equal("provider.activate.incompatible", scenario.Card.ActivateHint),
            () => Assert.False(scenario.Card.CanActivatePicked));
    }

    [Fact]
    public async Task ActivateHint_WhenPickedModelIsUntested_ShouldAskForATest()
    {
        var scenario = _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"), AiTestData.Model("claude-new", "NotTested"));
        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection()));

        scenario.Card.PickModel("claude-new");

        Assert.Equal("provider.activate.testFirst", scenario.Card.ActivateHint);
    }

    [Fact]
    public async Task TestPickedModelAsync_WhenCompatible_ShouldReportTheVerdictAndNotifyTheHost()
    {
        var scenario = _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "NotTested", "Claude petit"))
            .WithTestAnswer(HttpStatusCode.OK, AiTestData.TestResult("Compatible", "Outils reconnus."))
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible", "Claude petit"));
        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection()));
        scenario.Card.PickModel("claude-small");

        await scenario.ActAsync(card => card.TestPickedModelAsync());

        Assert.Multiple(
            () => Assert.Equal("provider.test.result|Claude petit|provider.test.verdict.compatible|Outils reconnus.", scenario.Card.Result),
            () => Assert.False(scenario.Card.ResultIsError),
            () => Assert.False(scenario.Card.Testing),
            () => Assert.Equal(1, scenario.ConnectionChanges));
    }

    [Fact]
    public async Task TestPickedModelAsync_WhenNoAnswer_ShouldReportTheTestUnavailable()
    {
        var scenario = _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "NotTested"))
            .WithTestNoAnswer();
        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection()));
        scenario.Card.PickModel("claude-small");

        await scenario.ActAsync(card => card.TestPickedModelAsync());

        Assert.Multiple(
            () => Assert.Equal("provider.test.unavailable", scenario.Card.Result),
            () => Assert.True(scenario.Card.ResultIsError),
            () => Assert.False(scenario.Card.Busy));
    }

    [Fact]
    public async Task ActivateAsync_WhenAccepted_ShouldMoveToSummaryAndNotifyTheHost()
    {
        var scenario = _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"))
            .WithActivateAnswer(HttpStatusCode.OK, AiTestData.Connection(active: true));
        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection()));

        await scenario.ActAsync(card => card.ActivateAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Card.Connection!.IsActive),
            () => Assert.Equal(4, scenario.Card.Step),
            () => Assert.Equal("provider.activate.done", scenario.Card.Notice),
            () => Assert.Equal(1, scenario.ConnectionChanges));
    }

    [Fact]
    public async Task ActivateAsync_WhenRejected_ShouldKeepTheStepAndShowTheServerMessage()
    {
        var scenario = _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"))
            .WithActivateAnswer(HttpStatusCode.Conflict, new { message = "Modèle non testé." });
        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection()));

        await scenario.ActAsync(card => card.ActivateAsync());

        Assert.Multiple(
            () => Assert.Equal("Modèle non testé.", scenario.Card.ActionError),
            () => Assert.Equal(0, scenario.ConnectionChanges),
            () => Assert.False(scenario.Card.Busy));
    }

    [Fact]
    public async Task DeleteAsync_WhenConfirmed_ShouldClearConnectionConsentAndKey()
    {
        var scenario = _fixture.CreateCard()
            .WithSavedConnection(AiTestData.Connection())
            .WithDeleteAnswer(HttpStatusCode.NoContent);
        scenario.Card.AskDelete();

        await scenario.ActAsync(card => card.DeleteAsync());

        Assert.Multiple(
            () => Assert.Null(scenario.Card.Connection),
            () => Assert.False(scenario.Card.Consent),
            () => Assert.False(scenario.Card.ConfirmDelete),
            () => Assert.Equal(1, scenario.Card.Step),
            () => Assert.Equal("provider.delete.done", scenario.Card.Notice),
            () => Assert.Equal(1, scenario.ConnectionChanges));
    }

    [Fact]
    public async Task DeleteAsync_WhenNoAnswer_ShouldKeepTheConnectionAndReportUnavailable()
    {
        var scenario = _fixture.CreateCard()
            .WithSavedConnection(AiTestData.Connection())
            .WithDeleteNoAnswer();
        scenario.Card.AskDelete();

        await scenario.ActAsync(card => card.DeleteAsync());

        Assert.Multiple(
            () => Assert.NotNull(scenario.Card.Connection),
            () => Assert.Equal("provider.delete.unavailable", scenario.Card.ActionError),
            () => Assert.False(scenario.Card.ConfirmDelete),
            () => Assert.Equal(0, scenario.ConnectionChanges));
    }

    [Fact]
    public async Task RefreshModelsAsync_WhenRefused_ShouldReportTheServerMessage()
    {
        var scenario = _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"))
            .WithRefreshAnswer(HttpStatusCode.Unauthorized, new { message = "Clé refusée." });
        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection()));

        await scenario.ActAsync(card => card.RefreshModelsAsync());

        Assert.Equal("Clé refusée.", scenario.Card.ActionError);
    }

    [Fact]
    public async Task ToggleAsync_WhenExpandedOnModelStepWithoutModels_ShouldLoadTheModels()
    {
        var scenario = _fixture.CreateCard()
            .WithSavedConnection(AiTestData.Connection(status: "ModelUnavailable"))
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"));

        await scenario.ActAsync(card => card.ToggleAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Card.Expanded),
            () => Assert.Equal("provider.toggle.collapse", scenario.Card.ToggleLabel),
            () => Assert.NotNull(scenario.Card.Models));
    }

    [Fact]
    public void AskDelete_WhenCalled_ShouldRequestConfirmationWithoutCallingTheServer()
    {
        var scenario = _fixture.CreateCard().WithSavedConnection(AiTestData.Connection());

        scenario.ActAsync(card => card.AskDelete());

        Assert.Multiple(
            () => Assert.True(scenario.Card.ConfirmDelete),
            () => Assert.Empty(scenario.Requests));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenFailedThenRetried_ShouldSendTheKeyAgainAndClearItOnSuccess()
    {
        var scenario = _fixture.CreateCard()
            .WithSaveAnswer(HttpStatusCode.InternalServerError, new { message = "Indisponible." })
            .WithSaveAnswer(HttpStatusCode.OK, AiTestData.Connection(status: "Connecting"))
            .WithModels("claude-small", AiTestData.Model("claude-small", "NotTested"));
        scenario.Card.GoToKeyStep();
        scenario.Card.Consent = true;
        scenario.Card.OnKeyInput(_validKey);
        await scenario.ActAsync(card => card.SaveKeyAsync());

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal(2, scenario.Requests.Count(request => request.Method == "PUT")),
            () => Assert.All(scenario.Requests.Where(request => request.Method == "PUT"), request => Assert.Contains(_validKey, request.Body!)),
            () => Assert.Equal(string.Empty, scenario.Card.ApiKey),
            () => Assert.Equal(3, scenario.Card.Step));
    }
}
