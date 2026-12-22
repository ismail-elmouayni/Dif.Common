using System.Net;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.Session;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiPendingActions;

/// <summary>Owns the pending list construction: the scripted pending route and the shared session whose count the list updates.</summary>
public sealed class AiPendingActionsFixture
{
    public AiPendingActionsScenario CreateList() => new();
}

/// <summary>The fluent scenario of the pending list: <c>With…</c> scripts the answer, <c>ActAsync</c> runs one action.</summary>
public sealed class AiPendingActionsScenario
{
    private readonly AiScriptedHttp _http = new();
    private readonly AiKeyTexts _texts = new();

    public AiChatSession Session { get; } = new();

    public AiPendingActionsViewModel List { get; private set; } = null!;

    public AiPendingActionsScenario()
    {
        List = new AiPendingActionsViewModel(new AiHarnessClient(_http.Http, new AiHarnessClientOptions()), _texts, Session);
    }

    public AiPendingActionsScenario WithPending(int count, params PendingAiActionDto[] items)
    {
        _http.Answer("GET", AiTestData.TenantPath("/actions/pending"), HttpStatusCode.OK, new PendingAiActionsResponse(count, items));
        return this;
    }

    public AiPendingActionsScenario WithPendingNoAnswer()
    {
        _http.NoAnswer("GET", AiTestData.TenantPath("/actions/pending"));
        return this;
    }

    public async Task<AiPendingActionsScenario> ActAsync(Func<AiPendingActionsViewModel, Task> action)
    {
        await action(List);
        return this;
    }

    public AiPendingActionsScenario Act(Action<AiPendingActionsViewModel> action)
    {
        action(List);
        return this;
    }
}
