using System.Net;
using System.Text.Json;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiProviderCard;

/// <summary>The provider card: the key step and the clearing of the key, the model step and its one action, and the deletion.</summary>
public sealed class AiProviderCardViewModelTests
{
    private const string _validKey = "sk-ant-api03-secret";
    private const string _save = $"PUT {AiProviderCardFixture.Route}";
    private const string _test = $"POST {AiProviderCardFixture.Route}/test";
    private const string _activate = $"POST {AiProviderCardFixture.Route}/activate";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    private readonly AiProviderCardFixture _fixture = new();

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
    public async Task SaveKeyAsync_WhenAccepted_ShouldClearTheKeyAndMoveToModelStep()
    {
        var scenario = _fixture.CreateCard()
            .WithSaveAnswer(HttpStatusCode.OK, AiTestData.Connection(status: "Connecting"))
            .WithModels("claude-small", AiTestData.Model("claude-small", "NotTested"));
        scenario.WithTypedKey(_validKey);

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Contains(_validKey, scenario.Requests.Single(request => request.Method == "PUT").Body!),
            () => Assert.Equal(string.Empty, scenario.Card.ApiKey),
            () => Assert.False(scenario.Card.ShowKey),
            () => Assert.Equal(AiProviderStep.Model, scenario.Card.Step),
            () => Assert.Equal("provider.key.saved", scenario.Card.Notice),
            () => Assert.Equal(1, scenario.ConnectionChanges),
            () => Assert.NotNull(scenario.Card.Models));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenRejectedWithFieldError_ShouldShowFieldErrorAndKeepTheKeyForRetry()
    {
        var scenario = _fixture.CreateCard()
            .WithSaveAnswer(HttpStatusCode.BadRequest, new { message = "La clé est refusée.", errors = new Dictionary<string, string[]> { ["apiKey"] = ["Clé invalide."] } });
        scenario.WithTypedKey(_validKey);

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal("Clé invalide.", scenario.Card.KeyError),
            () => Assert.Equal("La clé est refusée.", scenario.Card.FormError),
            () => Assert.Equal(_validKey, scenario.Card.ApiKey),
            () => Assert.Equal(AiProviderStep.Key, scenario.Card.Step),
            () => Assert.Equal(0, scenario.ConnectionChanges));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenNoAnswer_ShouldShowUnavailableAndKeepTheKeyForRetry()
    {
        var scenario = _fixture.CreateCard().WithSaveNoAnswer();
        scenario.WithTypedKey(_validKey);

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

        scenario.Act(card => card.OnKeyInput("  xyz-secret  "));

        Assert.Multiple(
            () => Assert.True(scenario.Card.KeyWarning),
            () => Assert.Equal("xyz-secret", scenario.Card.ApiKey));
    }

    [Fact]
    public void OnKeyInput_WhenPrefixMatches_ShouldNotWarn()
    {
        var scenario = _fixture.CreateCard();

        scenario.Act(card => card.OnKeyInput(_validKey));

        Assert.False(scenario.Card.KeyWarning);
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
            () => Assert.Equal(AiProviderStep.None, scenario.Card.Step),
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
    public void AskDelete_WhenCalled_ShouldRequestConfirmationWithoutCallingTheServer()
    {
        var scenario = _fixture.CreateCard().WithSavedConnection(AiTestData.Connection());

        scenario.Act(card => card.AskDelete());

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
        scenario.WithTypedKey(_validKey);
        await scenario.ActAsync(card => card.SaveKeyAsync());

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal(2, scenario.Requests.Count(request => request.Method == "PUT")),
            () => Assert.All(scenario.Requests.Where(request => request.Method == "PUT"), request => Assert.Contains(_validKey, request.Body!)),
            () => Assert.Equal(string.Empty, scenario.Card.ApiKey),
            () => Assert.Equal(AiProviderStep.Model, scenario.Card.Step));
    }

    [Fact]
    public async Task SyncConnectionAsync_WhenActiveAndUsable_ShouldBeUsedByTheAssistantWithTheKeyHintOnly_AC2_1()
    {
        var scenario = _fixture.CreateCard().WithModels("claude-small", AiTestData.Model("claude-small", "Compatible", "Claude petit"));

        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection(active: true, tools: true, keyHint: "9876")));

        Assert.Multiple(
            () => Assert.Equal("provider.used", scenario.Card.StateLabel),
            () => Assert.Equal(AiTone.Success, scenario.Card.StateTone),
            () => Assert.Equal("Claude petit", scenario.Card.SelectedModelName),
            () => Assert.Equal("9876", scenario.Card.Connection!.KeyHint),
            () => Assert.Equal(string.Empty, scenario.Card.ApiKey),
            () => Assert.Equal(AiProviderStep.None, scenario.Card.Step));
    }

    [Fact]
    public async Task SyncConnectionAsync_WhenActiveButKeyRefused_ShouldNotSayItIsUsed_AC2_3()
    {
        var scenario = _fixture.CreateCard();

        await scenario.ActAsync(card => card.SyncConnectionAsync(AiTestData.Connection(status: "Revoked", active: true, tools: true)));

        Assert.Multiple(
            () => Assert.Equal("provider.state.revoked", scenario.Card.StateLabel),
            () => Assert.False(scenario.Card.IsUsable));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenConsentIsMissing_ShouldAskForItAndSendNothing_AC4_2()
    {
        var scenario = _fixture.CreateCard().WithTypedKey(_validKey, consent: false);

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal("provider.consent.error", scenario.Card.ConsentError),
            () => Assert.Equal(AiProviderStep.Key, scenario.Card.Step),
            () => Assert.Equal(_validKey, scenario.Card.ApiKey),
            () => Assert.Empty(scenario.Requests));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenServerRefusesConsent_ShouldStayInTheStepAndKeepTheKey_AC4_5()
    {
        var scenario = _fixture.CreateCard()
            .WithSaveAnswer(HttpStatusCode.BadRequest, new { errors = new Dictionary<string, string[]> { ["acceptDataSharing"] = ["Accord requis."] } })
            .WithTypedKey(_validKey);

        await scenario.ActAsync(card => card.SaveKeyAsync());

        Assert.Multiple(
            () => Assert.Equal("Accord requis.", scenario.Card.ConsentError),
            () => Assert.Equal(AiProviderStep.Key, scenario.Card.Step),
            () => Assert.Equal(_validKey, scenario.Card.ApiKey));
    }

    [Fact]
    public void Close_WhenAKeyIsTyped_ShouldClearTheKeyAndTheUnsavedConsent_AC3_4()
    {
        var scenario = _fixture.CreateCard().WithTypedKey(_validKey);

        scenario.Act(card => card.Close());

        Assert.Multiple(
            () => Assert.Equal(AiProviderStep.None, scenario.Card.Step),
            () => Assert.Equal(string.Empty, scenario.Card.ApiKey),
            () => Assert.False(scenario.Card.Consent),
            () => Assert.Empty(scenario.Requests));
    }

    [Fact]
    public async Task OpenManageAsync_WhenConnectionCallsForAStep_ShouldOpenTheKeyOfARefusedOneElseTheModel_AC3_3()
    {
        var refused = _fixture.CreateCard().WithSavedConnection(AiTestData.Connection(status: "Revoked"));
        var connected = _fixture.CreateCard()
            .WithSavedConnection(AiTestData.Connection())
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"));

        await refused.ActAsync(card => card.OpenManageAsync());
        await connected.ActAsync(card => card.OpenManageAsync());

        Assert.Multiple(
            () => Assert.Equal(AiProviderStep.Key, refused.Card.Step),
            () => Assert.Equal(AiProviderStep.Model, connected.Card.Step),
            () => Assert.Equal("claude-small", connected.Card.PickedModelId));
    }

    [Theory]
    [InlineData("b", "b")]
    [InlineData("a", "c")]
    [InlineData("", "c")]
    public async Task OpenModelAsync_WhenOpened_ShouldPickTheStoredModelElseTheRecommendedOne_AC5_2(string stored, string expected)
    {
        var scenario = _fixture.CreateCard()
            .WithSavedConnection(AiTestData.Connection(modelId: stored))
            .WithModels(stored, AiTestData.Model("a", "Incompatible"), AiTestData.Model("b", "NotTested"), AiTestData.Model("c", "Compatible"));

        await scenario.ActAsync(card => card.OpenModelAsync());

        Assert.Multiple(
            () => Assert.Equal(expected, scenario.Card.PickedModelId),
            () => Assert.Equal("c", scenario.Card.RecommendedId),
            () => Assert.True(scenario.Card.CanUse));
    }

    [Fact]
    public async Task UseModelAsync_WhenStoredModelIsCompatible_ShouldActivateWithoutSavingOrTesting_AC5_4()
    {
        var scenario = await _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"))
            .WithActivateAnswer(HttpStatusCode.OK, AiTestData.Connection(active: true, tools: true))
            .WithPickedModelAsync("claude-small");

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Card.IsUsable),
            () => Assert.Equal(AiProviderStep.None, scenario.Card.Step),
            () => Assert.Equal(1, scenario.ConnectionChanges),
            () => Assert.Equal(new[] { $"POST {AiProviderCardFixture.Route}/activate" }, Writes(scenario)));
    }

    [Fact]
    public async Task UseModelAsync_WhenAnotherModelIsCompatible_ShouldSelectItWithoutAKeyThenActivate_AC5_4()
    {
        var scenario = await _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"), AiTestData.Model("claude-big", "Compatible"))
            .WithSaveAnswer(HttpStatusCode.OK, AiTestData.Connection(modelId: "claude-big", tools: true))
            .WithActivateAnswer(HttpStatusCode.OK, AiTestData.Connection(active: true, modelId: "claude-big", tools: true))
            .WithPickedModelAsync("claude-big");

        await scenario.ActAsync(card => card.UseModelAsync());

        var saved = JsonSerializer.Deserialize<SaveAiConnectionRequest>(scenario.Requests.Single(request => request.Method == "PUT").Body!, _json)!;
        Assert.Multiple(
            () => Assert.Null(saved.ApiKey),
            () => Assert.Equal("claude-big", saved.ModelId),
            () => Assert.Equal(new[] { $"PUT {AiProviderCardFixture.Route}", $"POST {AiProviderCardFixture.Route}/activate" }, Writes(scenario)));
    }

    [Fact]
    public async Task UseModelAsync_WhenUntestedModelIsCompatible_ShouldTestItThenActivate_AC5_5()
    {
        var scenario = await _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "NotTested"))
            .WithTestAnswer(HttpStatusCode.OK, AiTestData.TestResult("Compatible"))
            .WithActivateAnswer(HttpStatusCode.OK, AiTestData.Connection(active: true, tools: true))
            .WithPickedModelAsync("claude-small");

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Card.IsActive),
            () => Assert.False(scenario.Card.Testing),
            () => Assert.Equal(new[] { $"POST {AiProviderCardFixture.Route}/test", $"POST {AiProviderCardFixture.Route}/activate" }, Writes(scenario)));
    }

    [Fact]
    public async Task UseModelAsync_WhenTestSaysIncompatible_ShouldNotActivateAndSelectThePreviousModelAgain_AC5_6()
    {
        var scenario = await _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"), AiTestData.Model("claude-new", "NotTested", "Claude neuf"))
            .WithTestAnswer(HttpStatusCode.OK, AiTestData.TestResult("Incompatible", "Aucun outil appelé."))
            .WithSaveAnswer(HttpStatusCode.OK, AiTestData.Connection(tools: true))
            .WithPickedModelAsync("claude-new");

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.Equal("provider.test.result|Claude neuf|provider.test.verdict.incompatible|Aucun outil appelé.", scenario.Card.Result),
            () => Assert.True(scenario.Card.ResultIsError),
            () => Assert.Equal(AiProviderStep.Model, scenario.Card.Step),
            () => Assert.Contains("claude-small", scenario.Requests.Single(request => request.Method == "PUT").Body!),
            () => Assert.DoesNotContain(scenario.Requests, request => request.Path.EndsWith("/activate", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task UseModelAsync_WhenTestHasNoAnswer_ShouldReportItAndActivateNothing_AC5_6()
    {
        var scenario = await _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "NotTested"))
            .WithTestNoAnswer()
            .WithPickedModelAsync("claude-small");

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.Equal("provider.test.unavailable", scenario.Card.Result),
            () => Assert.False(scenario.Card.Busy),
            () => Assert.Equal(new[] { $"POST {AiProviderCardFixture.Route}/test" }, Writes(scenario)));
    }

    [Fact]
    public async Task UseModelAsync_WhenActivationIsRefused_ShouldKeepTheStepWithTheServerMessageAndReload_AC11_6()
    {
        var scenario = await _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible"))
            .WithActivateAnswer(HttpStatusCode.Conflict, new { message = "Modèle non testé." })
            .WithPickedModelAsync("claude-small");

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.Equal("Modèle non testé.", scenario.Card.ActionError),
            () => Assert.Equal(AiProviderStep.Model, scenario.Card.Step),
            () => Assert.Equal(1, scenario.ConnectionChanges),
            () => Assert.False(scenario.Card.Busy));
    }

    [Fact]
    public async Task UseModelAsync_WhenTheFailedTestLeavesThePreviousModelInError_ShouldTestThePreviousModelOnce_AC5_6()
    {
        // The provider refuses the list, so the error is recorded on the model still selected; selecting it again changes nothing on the server.
        var scenario = await WithActiveModelAndUntestedOne()
            .WithTestAnswer(HttpStatusCode.OK, AiTestData.TestResult("Compatible", "Quota dépassé.", "ProviderError"))
            .WithTestAnswer(HttpStatusCode.OK, AiTestData.TestResult("Compatible"))
            .WithSaveAnswer(HttpStatusCode.OK, AiTestData.Connection(status: "ProviderError", active: true))
            .WithReloadedConnection(AiTestData.Connection(active: true, tools: true))
            .WithPickedModelAsync("claude-new", AiTestData.Connection(active: true, tools: true));

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.Equal(new[] { _test, _save, _test }, Writes(scenario)),
            () => Assert.Equal(new[] { "?modelId=claude-new", "?modelId=claude-small" }, TestedModels(scenario)),
            () => Assert.Equal("provider.test.result|Claude neuf|provider.test.verdict.notRun|Quota dépassé.", scenario.Card.Result),
            () => Assert.Null(scenario.Card.ActionError),
            () => Assert.True(scenario.Card.IsUsable),
            () => Assert.Equal(AiProviderStep.Model, scenario.Card.Step));
    }

    [Fact]
    public async Task UseModelAsync_WhenThePreviousModelCannotBeRestored_ShouldShowTheRealStateAndStop_AC5_6()
    {
        var scenario = await WithActiveModelAndUntestedOne()
            .WithTestAnswer(HttpStatusCode.OK, AiTestData.TestResult("NotTested", "Quota dépassé.", "ProviderError"))
            .WithSaveAnswer(HttpStatusCode.BadGateway, new { message = "Fournisseur indisponible." })
            .WithReloadedConnection(AiTestData.Connection(status: "ProviderError", active: true))
            .WithPickedModelAsync("claude-new", AiTestData.Connection(active: true, tools: true));

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.Equal(new[] { _test, _save, _test }, Writes(scenario)),
            () => Assert.Equal("provider.restore.error|Claude petit|provider.state.providerError", scenario.Card.ActionError),
            () => Assert.Equal("provider.state.providerError", scenario.Card.StateLabel),
            () => Assert.Equal("claude-small", scenario.Card.PickedModelId),
            () => Assert.True(scenario.Card.CanUse));
    }

    [Fact]
    public async Task UseModelAsync_WhenNothingAnswersAndAModelWasInUse_ShouldSayItsStateIsUnknown_AC5_6()
    {
        var scenario = await WithActiveModelAndUntestedOne()
            .WithTestNoAnswer()
            .WithSaveNoAnswer()
            .WithPickedModelAsync("claude-new", AiTestData.Connection(active: true, tools: true));

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.Equal("provider.test.unavailable", scenario.Card.Result),
            () => Assert.Equal("provider.restore.unknown|Claude petit", scenario.Card.ActionError),
            () => Assert.Equal(new[] { _test, _save, _test }, Writes(scenario)),
            () => Assert.False(scenario.Card.Busy));
    }

    [Fact]
    public async Task UseModelAsync_WhenTestHasNoAnswerAndThePreviousModelIsRestored_ShouldOnlyReportTheTest_AC5_6()
    {
        var scenario = await WithActiveModelAndUntestedOne()
            .WithTestNoAnswer()
            .WithSaveAnswer(HttpStatusCode.OK, AiTestData.Connection(active: true, tools: true))
            .WithReloadedConnection(AiTestData.Connection(active: true, tools: true))
            .WithPickedModelAsync("claude-new", AiTestData.Connection(active: true, tools: true));

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.Equal("provider.test.unavailable", scenario.Card.Result),
            () => Assert.Null(scenario.Card.ActionError),
            () => Assert.Equal(new[] { _test, _save }, Writes(scenario)),
            () => Assert.True(scenario.Card.IsUsable));
    }

    [Theory]
    [InlineData("Connected", true)]
    [InlineData("ProviderError", false)]
    public async Task UseModelAsync_WhenTheStoredCompatibleModelIsInError_ShouldTestItAndActivateOnlyWhenConnected_AC5_4(string testStatus, bool activated)
    {
        var scenario = await _fixture.CreateCard()
            .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible", "Claude petit"))
            .WithTestAnswer(HttpStatusCode.OK, AiTestData.TestResult("Compatible", status: testStatus))
            .WithActivateAnswer(HttpStatusCode.OK, AiTestData.Connection(active: true, tools: true))
            .WithPickedModelAsync("claude-small", AiTestData.Connection(status: "ProviderError", active: true));

        await scenario.ActAsync(card => card.UseModelAsync());

        Assert.Multiple(
            () => Assert.Equal(activated ? [_test, _activate] : new[] { _test }, Writes(scenario)),
            () => Assert.Equal(activated, scenario.Card.IsUsable),
            () => Assert.Equal(!activated, scenario.Card.ResultIsError));
    }

    [Fact]
    public async Task RefreshModelsAsync_WhenThePickedModelIsStillListed_ShouldKeepIt_AC5_3()
    {
        var scenario = await WithActiveModelAndUntestedOne()
            .WithRefreshAnswer(HttpStatusCode.OK, AiTestData.Models("Anthropic", "claude-small", AiTestData.Model("claude-new", "NotTested"), AiTestData.Model("claude-small", "Compatible")))
            .WithPickedModelAsync("claude-new");

        await scenario.ActAsync(card => card.RefreshModelsAsync());

        Assert.Multiple(
            () => Assert.Equal("claude-new", scenario.Card.PickedModelId),
            () => Assert.Equal("provider.models.refreshed", scenario.Card.Result));
    }

    /// <summary>The assistant uses a compatible model, and another one is not tested yet.</summary>
    private AiProviderCardScenario WithActiveModelAndUntestedOne() => _fixture.CreateCard()
        .WithModels("claude-small", AiTestData.Model("claude-small", "Compatible", "Claude petit"), AiTestData.Model("claude-new", "NotTested", "Claude neuf"));

    private static string[] TestedModels(AiProviderCardScenario scenario) => scenario.Requests
        .Where(request => request.Path.EndsWith("/test", StringComparison.Ordinal))
        .Select(request => request.Query)
        .ToArray();

    /// <summary>The calls that change something on the server, in order.</summary>
    private static string[] Writes(AiProviderCardScenario scenario) =>
        scenario.Requests.Where(request => request.Method != "GET").Select(request => $"{request.Method} {request.Path}").ToArray();
}
