using System.Globalization;
using System.Net;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiChatPanel;

/// <summary>The assistant panel: the notices of the tenant and the connection, the send and its failures, the local state line, and the conversations.</summary>
public sealed class AiChatPanelViewModelTests
{
    private const string _message = "Bonjour";

    private readonly AiChatPanelFixture _fixture = new();

    [Fact]
    public async Task OpenAsync_WhenTenantSelected_ShouldLoadConversationsStatusAndActiveConnection()
    {
        var conversation = AiTestData.Conversation(AiTestData.ConversationId);
        var scenario = _fixture.CreatePanel()
            .WithConversations(conversation)
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true));

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Multiple(
            () => Assert.Single(scenario.Panel.Conversations),
            () => Assert.True(scenario.Panel.TenantStatus!.Enabled),
            () => Assert.NotNull(scenario.Panel.ActiveConnection),
            () => Assert.Null(scenario.Panel.Notice),
            () => Assert.True(scenario.Panel.CanChat));
    }

    [Fact]
    public async Task OpenAsync_WhenNoTenant_ShouldShowNoTenantNoticeWithoutCallingTheServer()
    {
        var scenario = _fixture.CreatePanel().WithTenant(null);

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Multiple(
            () => Assert.Equal("chat.notice.noTenant", scenario.Panel.Notice!.Text),
            () => Assert.Empty(scenario.Requests));
    }

    [Fact]
    public async Task OpenAsync_WhenSuspendedAndCallerIsAdministrator_ShouldShowWarningWithPolicyLink()
    {
        var scenario = _fixture.CreatePanel()
            .WithTenant(AiTestData.Tenant, isAdministrator: true)
            .WithConversations()
            .WithTenantStatus(suspended: true)
            .WithConnections(AiTestData.Connection(active: true));

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Multiple(
            () => Assert.Equal("chat.notice.suspended", scenario.Panel.Notice!.Text),
            () => Assert.Equal(AiNoticeSeverity.Warning, scenario.Panel.Notice!.Severity),
            () => Assert.True(scenario.Panel.Notice!.LinksToPolicy),
            () => Assert.False(scenario.Panel.CanChat));
    }

    [Fact]
    public async Task OpenAsync_WhenSuspendedAndCallerIsMember_ShouldNotOfferThePolicyLink()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus(suspended: true)
            .WithConnections(AiTestData.Connection(active: true));

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.False(scenario.Panel.Notice!.LinksToPolicy);
    }

    [Fact]
    public async Task OpenAsync_WhenAssistantDisabled_ShouldShowDisabledNotice()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus(enabled: false)
            .WithConnections(AiTestData.Connection(active: true));

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Equal("chat.notice.disabled", scenario.Panel.Notice!.Text);
    }

    [Fact]
    public async Task OpenAsync_WhenNoActiveConnectionAndNoLocalProvider_ShouldAskForAConnection()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: false));

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Multiple(
            () => Assert.Equal("chat.notice.noConnection", scenario.Panel.Notice!.Text),
            () => Assert.True(scenario.Panel.Notice!.LinksToConnections),
            () => Assert.False(scenario.Panel.CanChat));
    }

    [Fact]
    public async Task CanSend_WhenDraftIsBlankOrChatIsUsable_ShouldFollowTheDraftAndTheChat()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true));
        await scenario.ActAsync(panel => panel.OpenAsync());

        scenario.ActAsync(panel => panel.Draft = "   ");
        var blank = scenario.Panel.CanSend;
        scenario.ActAsync(panel => panel.Draft = _message);

        Assert.Multiple(
            () => Assert.False(blank),
            () => Assert.True(scenario.Panel.CanSend));
    }

    [Fact]
    public async Task SendAsync_WhenNoConversationShown_ShouldCreateOneThenSendAndShowTheAnswer()
    {
        var conversation = AiTestData.Conversation(AiTestData.ConversationId);
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithStartAnswer(HttpStatusCode.Created, conversation)
            .WithSendAnswer(conversation.Id, HttpStatusCode.OK, AiTestData.Turn("completed", null,
                AiTestData.Message(Guid.NewGuid(), conversation.Id, "user", _message, 0),
                AiTestData.Message(Guid.NewGuid(), conversation.Id, "assistant", "Bonjour !", 1)));
        await scenario.ActAsync(panel => panel.OpenAsync());
        scenario.ActAsync(panel => panel.Draft = _message);

        await scenario.ActAsync(panel => panel.SendAsync());

        Assert.Multiple(
            () => Assert.Equal(conversation.Id, scenario.Panel.CurrentConversationId),
            () => Assert.Equal(2, scenario.Panel.Messages.Count),
            () => Assert.Equal(string.Empty, scenario.Panel.Draft),
            () => Assert.False(scenario.Panel.IsBusy),
            () => Assert.Null(scenario.Panel.Error),
            () => Assert.Equal(conversation.Id, scenario.Panel.Conversations[0].Id));
    }

    [Fact]
    public async Task SendAsync_WhenTurnIsLimited_ShouldShowAWarningTurnNotice()
    {
        var scenario = (await ShownConversationAsync())
            .WithSendAnswer(AiTestData.ConversationId, HttpStatusCode.OK, AiTestData.Turn("limit_reached", null));
        scenario.ActAsync(panel => panel.Draft = _message);

        await scenario.ActAsync(panel => panel.SendAsync());

        Assert.Multiple(
            () => Assert.Equal("chat.turn.limitReached", scenario.Panel.TurnNotice),
            () => Assert.Equal("chat.turn.limitReached", scenario.Panel.Notice!.Text),
            () => Assert.Equal(AiNoticeSeverity.Warning, scenario.Panel.Notice!.Severity));
    }

    [Fact]
    public async Task SendAsync_WhenProviderFails_ShouldShowAnErrorNotice()
    {
        var scenario = (await ShownConversationAsync())
            .WithSendAnswer(AiTestData.ConversationId, HttpStatusCode.OK, AiTestData.Turn("provider_error", "Le fournisseur ne répond pas."));
        scenario.ActAsync(panel => panel.Draft = _message);

        await scenario.ActAsync(panel => panel.SendAsync());

        Assert.Multiple(
            () => Assert.Equal("Le fournisseur ne répond pas.", scenario.Panel.Notice!.Text),
            () => Assert.Equal(AiNoticeSeverity.Error, scenario.Panel.Notice!.Severity));
    }

    [Fact]
    public async Task SendAsync_WhenServerRejectsTheMessage_ShouldRestoreTheDraftAndShowTheServerMessage()
    {
        var scenario = (await ShownConversationAsync())
            .WithSendAnswer(AiTestData.ConversationId, HttpStatusCode.Conflict, new { message = "Conversation verrouillée." });
        scenario.ActAsync(panel => panel.Draft = _message);

        await scenario.ActAsync(panel => panel.SendAsync());

        Assert.Multiple(
            () => Assert.Equal("Conversation verrouillée.", scenario.Panel.Error),
            () => Assert.Equal(_message, scenario.Panel.Draft),
            () => Assert.False(scenario.Panel.IsBusy));
    }

    [Fact]
    public async Task SendAsync_WhenNoAnswer_ShouldReportNoAnswerAndReadTheMessagesBack()
    {
        var saved = AiTestData.Message(Guid.NewGuid(), AiTestData.ConversationId, "user", _message, 0);
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithMessages(AiTestData.ConversationId)
            .WithMessages(AiTestData.ConversationId, saved)
            .WithSendNoAnswer(AiTestData.ConversationId);
        await scenario.ActAsync(panel => panel.OpenAsync());
        await scenario.ActAsync(panel => panel.OpenConversationAsync(AiTestData.ConversationId));
        scenario.ActAsync(panel => panel.Draft = _message);

        await scenario.ActAsync(panel => panel.SendAsync());

        Assert.Multiple(
            () => Assert.Equal("chat.error.noAnswer", scenario.Panel.Error),
            () => Assert.Single(scenario.Panel.Messages),
            () => Assert.False(scenario.Panel.IsBusy));
    }

    [Fact]
    public async Task SendAsync_WhileTurnRuns_ShouldPollOnlyTheMessagesCreatedAfterTheLastShown()
    {
        var saved = AiTestData.Message(Guid.NewGuid(), AiTestData.ConversationId, "user", _message, 0);
        var reply = AiTestData.Message(Guid.NewGuid(), AiTestData.ConversationId, "assistant", "Réponse", 1);
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithMessages(AiTestData.ConversationId, saved)
            .WithMessages(AiTestData.ConversationId, saved, reply)
            .WithSendAnswerAfterOnePoll(AiTestData.ConversationId, HttpStatusCode.OK, AiTestData.Turn("completed", null, saved, reply));
        await scenario.ActAsync(panel => panel.OpenAsync());
        await scenario.ActAsync(panel => panel.OpenConversationAsync(AiTestData.ConversationId));
        scenario.ActAsync(panel => panel.Draft = _message);

        await scenario.ActAsync(panel => panel.SendAsync());

        var listings = scenario.Requests.Where(request => request.Method == "GET" && request.Path.EndsWith("/messages")).ToList();
        var after = Uri.EscapeDataString(saved.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        Assert.Multiple(
            () => Assert.DoesNotContain("after=", listings[0].Query),
            () => Assert.Contains($"after={after}", listings[^1].Query),
            () => Assert.Equal(2, scenario.Panel.Messages.Count));
    }

    [Fact]
    public async Task SendAsync_WhenTurnRepeatsAMessageAlreadyShown_ShouldNotDuplicateIt()
    {
        var shown = AiTestData.Message(Guid.NewGuid(), AiTestData.ConversationId, "user", _message, 0);
        var answer = AiTestData.Message(Guid.NewGuid(), AiTestData.ConversationId, "assistant", "Réponse", 1);
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithMessages(AiTestData.ConversationId, shown)
            .WithSendAnswer(AiTestData.ConversationId, HttpStatusCode.OK, AiTestData.Turn("completed", null, shown, answer));
        await scenario.ActAsync(panel => panel.OpenAsync());
        await scenario.ActAsync(panel => panel.OpenConversationAsync(AiTestData.ConversationId));
        scenario.ActAsync(panel => panel.Draft = _message);

        await scenario.ActAsync(panel => panel.SendAsync());

        Assert.Equal(2, scenario.Panel.Messages.Count);
    }

    [Fact]
    public async Task SendAsync_WhenConversationCannotBeCreated_ShouldRestoreTheDraftAndShowTheServerMessage()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithStartAnswer(HttpStatusCode.InternalServerError, new { message = "Création impossible." });
        await scenario.ActAsync(panel => panel.OpenAsync());
        scenario.ActAsync(panel => panel.Draft = _message);

        await scenario.ActAsync(panel => panel.SendAsync());

        Assert.Multiple(
            () => Assert.Equal("Création impossible.", scenario.Panel.Error),
            () => Assert.Equal(_message, scenario.Panel.Draft),
            () => Assert.Null(scenario.Panel.CurrentConversationId));
    }

    [Fact]
    public async Task SendAsync_WhenLocalProviderIsAllowedAndUsed_ShouldStartTheConversationWithIt()
    {
        var conversation = AiTestData.Conversation(AiTestData.ConversationId, AiChatPanelFixture.LocalProvider);
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus(providers: AiChatPanelFixture.LocalProvider)
            .WithConnections()
            .WithLocalStatus(AiTestData.LocalStatus("Ready"))
            .WithStartAnswer(HttpStatusCode.Created, conversation)
            .WithSendAnswer(conversation.Id, HttpStatusCode.OK, AiTestData.Turn());
        await scenario.ActAsync(panel => panel.OpenAsync());
        scenario.ActAsync(panel => panel.Draft = _message);

        await scenario.ActAsync(panel => panel.SendAsync());

        Assert.Multiple(
            () => Assert.Contains(AiChatPanelFixture.LocalProvider, scenario.Requests.Single(request => request.Method == "POST" && request.Path.EndsWith("/conversations", StringComparison.Ordinal)).Body!),
            () => Assert.Equal(conversation.Id, scenario.Panel.CurrentConversationId));
    }

    [Fact]
    public async Task LocalLine_WhenModelIsMissing_ShouldBeAnErrorWithTheStateText()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus(providers: AiChatPanelFixture.LocalProvider)
            .WithConnections()
            .WithLocalStatus(AiTestData.LocalStatus("ModelMissing"));

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Multiple(
            () => Assert.Equal("local.state.modelMissing", scenario.Panel.LocalLine!.Text),
            () => Assert.Equal(AiNoticeSeverity.Error, scenario.Panel.LocalLine!.Severity),
            () => Assert.False(scenario.Panel.CanChat));
    }

    [Fact]
    public async Task LocalLine_WhenLocalStatusUnreachable_ShouldShowUnknownAndNotBeUsable()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus(providers: AiChatPanelFixture.LocalProvider)
            .WithConnections()
            .WithLocalStatusNoAnswer();

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Panel.LocalFailed),
            () => Assert.Equal("local.state.unknown", scenario.Panel.LocalLine!.Text),
            () => Assert.False(scenario.Panel.CanChat));
    }

    [Fact]
    public async Task LocalLine_WhenLocalNotAllowedForAdministrator_ShouldExplainAndLinkToPolicy()
    {
        var scenario = _fixture.CreatePanel()
            .WithTenant(AiTestData.Tenant, isAdministrator: true)
            .WithConversations()
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true));

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Multiple(
            () => Assert.Equal("chat.notice.localDenied", scenario.Panel.LocalLine!.Text),
            () => Assert.True(scenario.Panel.LocalLine!.LinksToPolicy));
    }

    [Fact]
    public async Task LocalLine_WhenModelIsProvisionalWithoutEvaluationMode_ShouldBlockTheConversation()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus(providers: AiChatPanelFixture.LocalProvider)
            .WithConnections()
            .WithLocalStatus(AiTestData.LocalStatus("Ready", provisional: true, evaluation: false));

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Panel.LocalBlocked),
            () => Assert.Equal("local.notValidated", scenario.Panel.LocalLine!.Text),
            () => Assert.False(scenario.Panel.CanChat));
    }

    [Fact]
    public async Task OpenConversationAsync_WhenChosen_ShouldLoadItsMessages()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithMessages(AiTestData.ConversationId,
                AiTestData.Message(Guid.NewGuid(), AiTestData.ConversationId, "user", _message, 0),
                AiTestData.Message(Guid.NewGuid(), AiTestData.ConversationId, "assistant", "Réponse", 1));
        await scenario.ActAsync(panel => panel.OpenAsync());

        await scenario.ActAsync(panel => panel.OpenConversationAsync(AiTestData.ConversationId));

        Assert.Multiple(
            () => Assert.Equal(AiTestData.ConversationId, scenario.Panel.CurrentConversationId),
            () => Assert.Equal(2, scenario.Panel.Messages.Count),
            () => Assert.Equal("message.kind.user", scenario.Panel.KindLabel(scenario.Panel.Messages[0])));
    }

    [Fact]
    public async Task NewConversationAsync_WhenAccepted_ShouldAddItFirstAndClearTheShownMessages()
    {
        var created = AiTestData.Conversation(AiTestData.OtherConversationId);
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithMessages(AiTestData.ConversationId, AiTestData.Message(Guid.NewGuid(), AiTestData.ConversationId))
            .WithStartAnswer(HttpStatusCode.Created, created);
        await scenario.ActAsync(panel => panel.OpenAsync());
        await scenario.ActAsync(panel => panel.OpenConversationAsync(AiTestData.ConversationId));

        await scenario.ActAsync(panel => panel.NewConversationAsync());

        Assert.Multiple(
            () => Assert.Equal(AiTestData.OtherConversationId, scenario.Panel.Conversations[0].Id),
            () => Assert.Equal(AiTestData.OtherConversationId, scenario.Panel.CurrentConversationId),
            () => Assert.Empty(scenario.Panel.Messages));
    }

    [Fact]
    public async Task DeleteConversationAsync_WhenShown_ShouldRemoveItAndClearTheMessages()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithMessages(AiTestData.ConversationId, AiTestData.Message(Guid.NewGuid(), AiTestData.ConversationId))
            .WithDeleteAnswer(AiTestData.ConversationId, HttpStatusCode.NoContent);
        await scenario.ActAsync(panel => panel.OpenAsync());
        await scenario.ActAsync(panel => panel.OpenConversationAsync(AiTestData.ConversationId));

        await scenario.ActAsync(panel => panel.DeleteConversationAsync(AiTestData.ConversationId));

        Assert.Multiple(
            () => Assert.Empty(scenario.Panel.Conversations),
            () => Assert.Null(scenario.Panel.CurrentConversationId),
            () => Assert.Empty(scenario.Panel.Messages));
    }

    [Fact]
    public async Task DeleteConversationAsync_WhenRefused_ShouldKeepTheConversationAndReportTheError()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithDeleteAnswer(AiTestData.ConversationId, HttpStatusCode.InternalServerError);
        await scenario.ActAsync(panel => panel.OpenAsync());

        await scenario.ActAsync(panel => panel.DeleteConversationAsync(AiTestData.ConversationId));

        Assert.Multiple(
            () => Assert.Single(scenario.Panel.Conversations),
            () => Assert.Equal("chat.error.delete", scenario.Panel.Error));
    }

    [Fact]
    public async Task StopAsync_WhenRefused_ShouldReportTheStopError()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithMessages(AiTestData.ConversationId)
            .WithStopAnswer(AiTestData.ConversationId, HttpStatusCode.InternalServerError);
        await scenario.ActAsync(panel => panel.OpenAsync());
        await scenario.ActAsync(panel => panel.OpenConversationAsync(AiTestData.ConversationId));

        await scenario.ActAsync(panel => panel.StopAsync());

        Assert.Equal("chat.error.stop", scenario.Panel.Error);
    }

    [Fact]
    public async Task SetTenantAsync_WhenTenantChanges_ShouldDropTheConversationsAndTheStatus()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true));
        await scenario.ActAsync(panel => panel.OpenAsync());

        await scenario.ActAsync(panel => panel.SetTenantAsync(AiTestData.OtherTenant));

        Assert.Multiple(
            () => Assert.Equal(AiTestData.OtherTenant, scenario.Panel.TenantId),
            () => Assert.Empty(scenario.Panel.Conversations),
            () => Assert.Null(scenario.Panel.TenantStatus),
            () => Assert.Null(scenario.Panel.CurrentConversationId));
    }

    [Fact]
    public async Task SetTenantAsync_WhenSameTenant_ShouldKeepTheConversations()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true));
        await scenario.ActAsync(panel => panel.OpenAsync());

        await scenario.ActAsync(panel => panel.SetTenantAsync(AiTestData.Tenant));

        Assert.Single(scenario.Panel.Conversations);
    }

    [Fact]
    public void ToolCallCapability_WhenEnvelopeNamesACapability_ShouldReturnItsLabel()
    {
        var scenario = _fixture.CreatePanel().WithText("capability.get_company", "Société");

        var label = scenario.Panel.ToolCallCapability("{\"capability\":\"get_company\"}");
        var raw = scenario.Panel.ToolCallCapability("pas du json");

        Assert.Multiple(
            () => Assert.Equal("Société", label),
            () => Assert.Equal("pas du json", raw));
    }

    [Fact]
    public async Task ShowsProviderChoice_WhenConnectionAndLocalAreUsableBeforeAConversation_ShouldOfferTheChoice()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations()
            .WithTenantStatus(providers: AiChatPanelFixture.LocalProvider)
            .WithConnections(AiTestData.Connection(active: true))
            .WithLocalStatus(AiTestData.LocalStatus("Ready"));

        await scenario.ActAsync(panel => panel.OpenAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Panel.ShowsProviderChoice),
            () => Assert.False(scenario.Panel.ShowsLocal),
            () => Assert.Equal("claude-small", scenario.Panel.ModelText));
    }

    private async Task<AiChatPanelScenario> ShownConversationAsync()
    {
        var scenario = _fixture.CreatePanel()
            .WithConversations(AiTestData.Conversation(AiTestData.ConversationId))
            .WithTenantStatus()
            .WithConnections(AiTestData.Connection(active: true))
            .WithMessages(AiTestData.ConversationId);
        await scenario.ActAsync(panel => panel.OpenAsync());
        await scenario.ActAsync(panel => panel.OpenConversationAsync(AiTestData.ConversationId));
        return scenario;
    }
}
