using System.Net;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiConnections;

/// <summary>The account page: one card per provider without the local assistant, the active connection, the local state and the reload after a change.</summary>
public sealed class AiConnectionsViewModelTests
{
    private readonly AiConnectionsFixture _fixture = new();

    [Fact]
    public async Task LoadAsync_WhenProvidersAndConnectionsLoad_ShouldBuildOneCardPerRemoteProvider()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo(), AiTestData.OpenAiInfo(), new("LocalCompta", "Local", "", "", ""))
            .WithConnections(AiTestData.Connection("Anthropic", active: true), AiTestData.Connection("OpenAI"));

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Multiple(
            () => Assert.Equal(new[] { "Anthropic", "OpenAI" }, scenario.Page.Cards.Select(card => card.Provider).ToArray()),
            () => Assert.Equal("Anthropic", scenario.Page.ActiveProvider),
            () => Assert.Null(scenario.Page.LoadError),
            () => Assert.False(scenario.Page.Loading));
    }

    [Fact]
    public async Task LoadAsync_WhenProvidersUnreachable_ShouldReportUnavailableAndStillReadTheMcpAddress()
    {
        var scenario = _fixture.CreatePage()
            .WithProvidersNoAnswer()
            .WithConnections()
            .WithMcpInfo("https://mcp.test/mcp");

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Multiple(
            () => Assert.Equal("common.unavailable", scenario.Page.LoadError),
            () => Assert.Equal("https://mcp.test/mcp", scenario.Page.McpServer?.ServerUrl),
            () => Assert.Empty(scenario.Page.Cards));
    }

    [Fact]
    public async Task LoadAsync_WhenConnectionsRejected_ShouldReportLoadError()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo())
            .WithConnectionsRejected();

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Equal("connections.loadError", scenario.Page.LoadError);
    }

    [Fact]
    public async Task LoadAsync_WhenTenantGiven_ShouldReadTheLocalStateOfTheTenant()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo())
            .WithConnections()
            .WithLocalStatus(AiTestData.LocalStatus("Loading"));

        await scenario.ActAsync(page => page.LoadAsync(AiTestData.Tenant));

        Assert.Multiple(
            () => Assert.Equal(AiTestData.Tenant, scenario.Page.TenantId),
            () => Assert.Equal("Loading", scenario.Page.LocalStatus?.State));
    }

    [Fact]
    public async Task LoadAsync_WhenNoTenantGiven_ShouldNotReadTheLocalState()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo())
            .WithConnections();

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Multiple(
            () => Assert.Null(scenario.Page.LocalStatus),
            () => Assert.DoesNotContain(scenario.Requests, request => request.Path.EndsWith("/local/status", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task LoadAsync_WhenMcpInfoAvailable_ShouldExposeTheServerAddress()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders()
            .WithConnections()
            .WithMcpInfo("https://mcp.test/mcp");

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Equal("https://mcp.test/mcp", scenario.Page.McpServer?.ServerUrl);
    }

    [Fact]
    public async Task LoadAsync_WhenOneProviderIsActive_ShouldPutItApartFromTheOthers_AC3()
    {
        var scenario = await _fixture.CreatePage().LoadedWithActiveProviderAsync();

        Assert.Multiple(
            () => Assert.Equal("Anthropic", scenario.Page.ActiveCard?.Provider),
            () => Assert.Equal("OpenAI", Assert.Single(scenario.Page.OtherCards).Provider),
            () => Assert.False(scenario.Page.HasNoConnection));
    }

    [Fact]
    public async Task OpenAsync_WhenAnotherProviderIsOpen_ShouldCloseItAndClearItsKey_AC3_4()
    {
        var scenario = await _fixture.CreatePage().LoadedWithActiveProviderAsync();
        var openAi = scenario.Page.CardFor("OpenAI")!;
        await scenario.ActAsync(page => page.OpenAsync(openAi));
        openAi.OnKeyInput("sk-secret");
        var stepOfOpenAi = openAi.Step;

        await scenario.ActAsync(page => page.OpenAsync(page.ActiveCard!, AiProviderStep.Model));

        Assert.Multiple(
            () => Assert.Equal(AiProviderStep.Key, stepOfOpenAi),
            () => Assert.Equal(AiProviderStep.None, openAi.Step),
            () => Assert.Equal(string.Empty, openAi.ApiKey),
            () => Assert.Equal("Anthropic", scenario.Page.OpenCard?.Provider),
            () => Assert.Equal("aih-step-Anthropic", scenario.Page.TakeFocusTarget()));
    }

    [Fact]
    public async Task Cancel_WhenAStepIsOpen_ShouldCloseItAndGiveTheFocusBackToItsButton_AC13_2()
    {
        var scenario = await _fixture.CreatePage().LoadedWithActiveProviderAsync();
        await scenario.ActAsync(page => page.OpenAsync(page.CardFor("OpenAI")!));

        scenario.Page.Cancel();

        Assert.Multiple(
            () => Assert.Null(scenario.Page.OpenCard),
            () => Assert.Equal("aih-connect-OpenAI", scenario.Page.TakeFocusTarget()),
            () => Assert.Null(scenario.Page.TakeFocusTarget()));
    }

    [Fact]
    public async Task SaveKeyAsync_WhenRefused_ShouldFocusTheKeyField_AC4_5()
    {
        var scenario = _fixture.CreatePage().WithSaveAnswer("OpenAI", HttpStatusCode.BadRequest, new { message = "Clé refusée." });
        await scenario.LoadedWithActiveProviderAsync();
        var openAi = scenario.Page.CardFor("OpenAI")!;
        await scenario.ActAsync(page => page.OpenAsync(openAi));
        openAi.Consent = true;
        openAi.OnKeyInput("sk-secret");

        await scenario.ActAsync(page => page.SaveKeyAsync(openAi));

        Assert.Multiple(
            () => Assert.Equal("aih-key-OpenAI", scenario.Page.TakeFocusTarget()),
            () => Assert.Null(scenario.Page.Message));
    }

    [Fact]
    public async Task UseModelAsync_WhenActivated_ShouldReloadAndAnnounceTheProviderAndTheModel_AC5_7()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo())
            .WithConnections(AiTestData.Connection("Anthropic", tools: true))
            .WithConnections(AiTestData.Connection("Anthropic", active: true, tools: true))
            .WithActivateAnswer("Anthropic", AiTestData.Connection("Anthropic", active: true, tools: true))
            .WithModels("Anthropic", AiTestData.Models("Anthropic", "claude-small", AiTestData.Model("claude-small", "Compatible", "Claude petit")));
        await scenario.ActAsync(page => page.LoadAsync());
        var card = scenario.Page.CardFor("Anthropic")!;
        await scenario.ActAsync(page => page.OpenAsync(card));

        await scenario.ActAsync(page => page.UseModelAsync(card));

        Assert.Multiple(
            () => Assert.Equal("Anthropic", scenario.Page.ActiveProvider),
            () => Assert.Null(scenario.Page.OpenCard),
            () => Assert.Equal("connections.activated|Claude|Claude petit", scenario.Page.Message),
            () => Assert.Equal("aih-provider-Anthropic", scenario.Page.TakeFocusTarget()),
            () => Assert.Equal(2, scenario.Requests.Count(request => request.Path == "/ai/connections")));
    }

    [Fact]
    public async Task DeleteAsync_WhenConfirmed_ShouldAnnounceItAndPutTheProviderBackInTheList_AC14_2()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo())
            .WithConnections(AiTestData.Connection("Anthropic", active: true, tools: true))
            .WithConnections()
            .WithModels("Anthropic", AiTestData.Models("Anthropic", "claude-small", AiTestData.Model("claude-small", "Compatible")))
            .WithDeleteAnswer("Anthropic");
        await scenario.ActAsync(page => page.LoadAsync());
        var card = scenario.Page.ActiveCard!;
        card.AskDelete();
        var deletedBeforeTheConfirmation = scenario.Requests.Any(request => request.Method == "DELETE");

        await scenario.ActAsync(page => page.DeleteAsync(card));

        Assert.Multiple(
            () => Assert.False(deletedBeforeTheConfirmation),
            () => Assert.Null(scenario.Page.ActiveCard),
            () => Assert.True(scenario.Page.HasNoConnection),
            () => Assert.Equal("provider.delete.done", scenario.Page.Message));
    }

    [Fact]
    public async Task ChangeTenantAsync_WhenTenantChanges_ShouldCloseTheStepAndReadOnlyTheLocalStateAgain_AC6_4()
    {
        var scenario = _fixture.CreatePage().WithLocalStatus(AiTestData.LocalStatus());
        await scenario.LoadedWithActiveProviderAsync();
        await scenario.ActAsync(page => page.OpenAsync(page.CardFor("OpenAI")!));
        var before = scenario.Requests.Count;

        await scenario.ActAsync(page => page.ChangeTenantAsync(AiTestData.OtherTenant));

        Assert.Multiple(
            () => Assert.Null(scenario.Page.OpenCard),
            () => Assert.Null(scenario.Page.LocalStatus),
            () => Assert.EndsWith($"{AiTestData.OtherTenant:D}/ai/local/status", Assert.Single(scenario.Requests.Skip(before)).Path));
    }

    [Fact]
    public async Task ChangeTenantAsync_WhenTheNewStateIsNotReadYet_ShouldAlreadyHideTheOldOne()
    {
        var gate = new TaskCompletionSource();
        var scenario = _fixture.CreatePage().WithLocalStatus(AiTestData.LocalStatus()).WithLocalStatusHeld(AiTestData.OtherTenant, gate.Task);
        await scenario.LoadedWithActiveProviderAsync();
        var shown = new List<bool>();
        scenario.Page.PropertyChanged += (_, _) => shown.Add(scenario.Page.LocalStatus is not null);

        var change = scenario.Page.ChangeTenantAsync(AiTestData.OtherTenant);
        var whileReading = shown.ToArray();
        gate.SetResult();
        await change;

        Assert.Multiple(
            () => Assert.NotEmpty(whileReading),
            () => Assert.DoesNotContain(true, whileReading),
            () => Assert.NotNull(scenario.Page.LocalStatus));
    }

    [Fact]
    public async Task UseModelAsync_WhenTheConnectionsCannotBeReadAgain_ShouldKeepOneActiveProvider_AC5_7()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo(), AiTestData.OpenAiInfo())
            .WithConnections(AiTestData.Connection("Anthropic", active: true, tools: true), AiTestData.Connection("OpenAI", modelId: "gpt", tools: true))
            .WithConnectionsRejected()
            .WithActivateAnswer("OpenAI", AiTestData.Connection("OpenAI", active: true, modelId: "gpt", tools: true))
            .WithModels("Anthropic", AiTestData.Models("Anthropic", "claude-small", AiTestData.Model("claude-small", "Compatible")))
            .WithModels("OpenAI", AiTestData.Models("OpenAI", "gpt", AiTestData.Model("gpt", "Compatible")));
        await scenario.ActAsync(page => page.LoadAsync());
        var openAi = scenario.Page.CardFor("OpenAI")!;
        await scenario.ActAsync(page => page.OpenAsync(openAi));

        await scenario.ActAsync(page => page.UseModelAsync(openAi));

        Assert.Multiple(
            () => Assert.Equal("OpenAI", Assert.Single(scenario.Page.Cards, card => card.IsActive).Provider),
            () => Assert.Equal("OpenAI", scenario.Page.ActiveProvider),
            () => Assert.Equal("connections.activated|OpenAI|gpt", scenario.Page.Message));
    }

    [Fact]
    public async Task Message_WhenAConnectionIsRevokedAfterAnotherResult_ShouldBeTheLatestResult_AC10_3()
    {
        var connection = AiTestData.McpConnection("Claude");
        var scenario = _fixture.CreatePage()
            .WithActivateAnswer("Anthropic", AiTestData.Connection("Anthropic", active: true, tools: true))
            .WithRevocableConnection(connection);
        await scenario.LoadedWithActiveProviderAsync();
        await scenario.ActAsync(page => page.OpenAsync(page.ActiveCard!, AiProviderStep.Model));
        await scenario.ActAsync(page => page.UseModelAsync(page.ActiveCard!));
        var first = scenario.Page.Message;

        scenario.Page.Mcp.AskRevoke(connection);
        await scenario.ActAsync(page => page.Mcp.ConfirmRevokeAsync());
        var second = scenario.Page.Message;
        scenario.Page.ClearMessage();

        Assert.Multiple(
            () => Assert.Equal("connections.activated|Claude|Claude petit", first),
            () => Assert.Equal("mcp.revoke.status|Claude", second),
            () => Assert.Null(scenario.Page.Message));
    }

    [Fact]
    public async Task OpenAsync_WhenTheKeyStepIsAlreadyOpen_ShouldKeepTheTypedKeyAndFocusTheStep()
    {
        var scenario = await _fixture.CreatePage().LoadedWithActiveProviderAsync();
        var card = scenario.Page.ActiveCard!;
        await scenario.ActAsync(page => page.OpenAsync(card, AiProviderStep.Key));
        card.OnKeyInput("sk-ant-secret");
        scenario.Page.TakeFocusTarget();

        await scenario.ActAsync(page => page.OpenAsync(card, AiProviderStep.Key));

        Assert.Multiple(
            () => Assert.Equal("sk-ant-secret", card.ApiKey),
            () => Assert.Equal("aih-step-Anthropic", scenario.Page.TakeFocusTarget()));
    }
}
