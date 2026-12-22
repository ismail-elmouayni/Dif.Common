using System.Net;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiChatPanel;

/// <summary>Owns the chat panel construction: the local provider of the host, the polls that never fire unless a test asks, and the scripted routes.</summary>
public sealed class AiChatPanelFixture
{
    public const string LocalProvider = "LocalCompta";

    public AiChatPanelScenario CreatePanel() => new();
}

/// <summary>
/// The fluent scenario of the panel. <c>With…</c> scripts the answers and the tenant; <c>ActAsync</c> applies the tenant once, before the first
/// async action, and then runs the action.
/// </summary>
public sealed class AiChatPanelScenario
{
    private readonly AiScriptedHttp _http = new();
    private readonly AiKeyTexts _texts = new();
    private readonly AiViewModelOptions _options = new()
    {
        LocalProviderId = AiChatPanelFixture.LocalProvider,
        Delay = (_, ct) => Task.Delay(Timeout.Infinite, ct),
    };
    private AiChatPanelViewModel? _panel;
    private Guid? _tenant = AiTestData.Tenant;
    private bool _administrator;
    private bool _tenantApplied;

    public AiChatPanelViewModel Panel => _panel ??= new AiChatPanelViewModel(new AiHarnessClient(_http.Http, new AiHarnessClientOptions()), _texts, _options);

    public IReadOnlyList<AiRecordedRequest> Requests => _http.Requests;

    /// <summary>The tenant the panel starts on. A null tenant leaves the panel without one.</summary>
    public AiChatPanelScenario WithTenant(Guid? tenant, bool isAdministrator = false)
    {
        _tenant = tenant;
        _administrator = isAdministrator;
        return this;
    }

    public AiChatPanelScenario WithText(string key, string text)
    {
        _texts.WithText(key, text);
        return this;
    }

    public AiChatPanelScenario WithTenantStatus(bool enabled = true, bool suspended = false, params string[] providers) =>
        Script(() => _http.Answer("GET", AiTestData.TenantPath("/status"), HttpStatusCode.OK, AiTestData.TenantStatus(enabled, suspended, providers)));

    public AiChatPanelScenario WithConnections(params AiConnectionResponse[] connections) =>
        Script(() => _http.Answer("GET", "/ai/connections", HttpStatusCode.OK, connections));

    public AiChatPanelScenario WithLocalStatus(LocalAiStatusResponse status) =>
        Script(() => _http.Answer("GET", AiTestData.TenantPath("/local/status"), HttpStatusCode.OK, status));

    public AiChatPanelScenario WithLocalStatusNoAnswer() =>
        Script(() => _http.NoAnswer("GET", AiTestData.TenantPath("/local/status")));

    public AiChatPanelScenario WithConversations(params AiConversationResponse[] conversations) =>
        Script(() => _http.Answer("GET", AiTestData.TenantPath("/conversations"), HttpStatusCode.OK, AiTestData.Paged(conversations.Length, conversations)));

    /// <summary>Scripts the messages of a conversation; a second call queues the next answer (the reading back after a failure).</summary>
    public AiChatPanelScenario WithMessages(Guid conversationId, params AiMessageResponse[] messages) =>
        Script(() => _http.Answer("GET", AiTestData.TenantPath($"/conversations/{conversationId:D}/messages"), HttpStatusCode.OK, AiTestData.Paged(messages.Length, messages)));

    public AiChatPanelScenario WithStartAnswer(HttpStatusCode status, object? body = null) =>
        Script(() => _http.Answer("POST", AiTestData.TenantPath("/conversations"), status, body));

    public AiChatPanelScenario WithSendAnswer(Guid conversationId, HttpStatusCode status, object? body = null) =>
        Script(() => _http.Answer("POST", AiTestData.TenantPath($"/conversations/{conversationId:D}/messages"), status, body));

    public AiChatPanelScenario WithSendNoAnswer(Guid conversationId) =>
        Script(() => _http.NoAnswer("POST", AiTestData.TenantPath($"/conversations/{conversationId:D}/messages")));

    /// <summary>
    /// The first poll round runs at once; the second one releases the held send answer. The send is therefore answered only after one poll has
    /// read the messages, so the polls of a running turn can be observed before the turn ends.
    /// </summary>
    public AiChatPanelScenario WithSendAnswerAfterOnePoll(Guid conversationId, HttpStatusCode status, object? body = null)
    {
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var rounds = 0;
        _options.Delay = (_, ct) =>
        {
            if (rounds++ == 0)
            {
                return Task.CompletedTask;
            }

            released.TrySetResult();
            return Task.Delay(Timeout.Infinite, ct);
        };
        return Script(() => _http.AnswerAfter("POST", AiTestData.TenantPath($"/conversations/{conversationId:D}/messages"), status, released.Task, body));
    }

    public AiChatPanelScenario WithStopAnswer(Guid conversationId, HttpStatusCode status) =>
        Script(() => _http.Answer("POST", AiTestData.TenantPath($"/conversations/{conversationId:D}/stop"), status));

    public AiChatPanelScenario WithDeleteAnswer(Guid conversationId, HttpStatusCode status, object? body = null) =>
        Script(() => _http.Answer("DELETE", AiTestData.TenantPath($"/conversations/{conversationId:D}"), status, body));

    public async Task<AiChatPanelScenario> ActAsync(Func<AiChatPanelViewModel, Task> action)
    {
        await ApplyTenantAsync();
        await action(Panel);
        return this;
    }

    public AiChatPanelScenario ActAsync(Action<AiChatPanelViewModel> action)
    {
        action(Panel);
        return this;
    }

    private async Task ApplyTenantAsync()
    {
        if (_tenantApplied)
        {
            return;
        }

        _tenantApplied = true;
        await Panel.SetTenantAsync(_tenant, _administrator);
    }

    private AiChatPanelScenario Script(Action script)
    {
        script();
        return this;
    }
}
