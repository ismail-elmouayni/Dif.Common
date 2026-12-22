using System.Net;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiConfirmation;

/// <summary>Owns the confirmation construction: the scripted action, decision and recheck routes, and the texts of the scenario.</summary>
public sealed class AiConfirmationFixture
{
    public static readonly string ActionPath = AiTestData.TenantPath($"/actions/{AiTestData.ActionId:D}");

    public AiConfirmationScenario CreateConfirmation() => new();
}

/// <summary>The fluent scenario of one confirmation: <c>With…</c> scripts the answers, <c>ActAsync</c> runs one decision or read.</summary>
public sealed class AiConfirmationScenario
{
    private readonly AiScriptedHttp _http = new();
    private readonly AiKeyTexts _texts = new();
    private AiConfirmationViewModel? _confirmation;

    public AiConfirmationViewModel Confirmation => _confirmation ??= Build();

    /// <summary>How many decision attempts the host was told about.</summary>
    public int DecisionAttempts { get; private set; }

    public IReadOnlyList<AiRecordedRequest> Requests => _http.Requests;

    public AiConfirmationScenario WithText(string key, string text)
    {
        _texts.WithText(key, text);
        return this;
    }

    /// <summary>Scripts the action read. A second call queues the next read (the state read back after a lost answer).</summary>
    public AiConfirmationScenario WithAction(AiActionResponse action)
    {
        _http.Answer("GET", AiConfirmationFixture.ActionPath, HttpStatusCode.OK, action);
        return this;
    }

    public AiConfirmationScenario WithActionNotFound()
    {
        _http.Answer("GET", AiConfirmationFixture.ActionPath, HttpStatusCode.NotFound, new { message = "Introuvable." });
        return this;
    }

    public AiConfirmationScenario WithDecisionAnswer(HttpStatusCode status, object? body = null)
    {
        _http.Answer("POST", $"{AiConfirmationFixture.ActionPath}/decision", status, body);
        return this;
    }

    public AiConfirmationScenario WithDecisionNoAnswer()
    {
        _http.NoAnswer("POST", $"{AiConfirmationFixture.ActionPath}/decision");
        return this;
    }

    public AiConfirmationScenario WithRecheckAnswer(HttpStatusCode status, object? body = null)
    {
        _http.Answer("POST", $"{AiConfirmationFixture.ActionPath}/recheck", status, body);
        return this;
    }

    public AiConfirmationScenario WithRecheckNoAnswer()
    {
        _http.NoAnswer("POST", $"{AiConfirmationFixture.ActionPath}/recheck");
        return this;
    }

    public async Task<AiConfirmationScenario> ActAsync(Func<AiConfirmationViewModel, Task> action)
    {
        await action(Confirmation);
        return this;
    }

    public AiConfirmationScenario Act(Action<AiConfirmationViewModel> action)
    {
        action(Confirmation);
        return this;
    }

    private AiConfirmationViewModel Build()
    {
        var confirmation = new AiConfirmationViewModel(new AiHarnessClient(_http.Http, new AiHarnessClientOptions()), _texts);
        confirmation.DecisionAttempted += () =>
        {
            DecisionAttempts++;
            return Task.CompletedTask;
        };
        return confirmation;
    }

    /// <summary>Loads the action of the scenario, the tenant and the action identifier the routes are scripted for.</summary>
    public async Task<AiConfirmationScenario> LoadAsync()
    {
        await Confirmation.LoadAsync(AiTestData.Tenant, AiTestData.ActionId);
        return this;
    }
}
