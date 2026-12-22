using System.Net;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiPolicy;

/// <summary>Owns the policy construction: the scripted policy, audit, save and state routes, and the default policy of the tests.</summary>
public sealed class AiPolicyFixture
{
    public const string Banking = "Banking";

    public static readonly string PolicyPath = AiTestData.TenantPath("/policy");

    public static readonly string AuditPath = AiTestData.TenantPath("/actions");

    /// <summary>A policy with a banking family: read allowed, validation and transmission always confirmed, the Anthropic provider allowed.</summary>
    public static AiPolicyResponse DefaultPolicy(DateTimeOffset? suspendedAt = null) => AiTestData.Policy(
        enabled: true,
        suspendedAt,
        ["Anthropic"],
        AiTestData.Rule(Banking, "Read", "Allowed"),
        AiTestData.Rule(Banking, "Validate", "RequireConfirmation"),
        AiTestData.Rule(Banking, "Transmit", "Forbidden"));

    public static AiActionAuditResponse AuditRow() => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        AiTestData.ConversationId,
        "Anthropic",
        "claude-small",
        "get_company",
        "Read",
        "Allowed",
        "Succeeded",
        null,
        "société",
        null,
        AiTestData.Now,
        null);

    public AiPolicyScenario CreatePolicy() => new();
}

/// <summary>The fluent scenario of the policy form: <c>With…</c> scripts the answers, <c>ActAsync</c> runs one action on the form.</summary>
public sealed class AiPolicyScenario
{
    private readonly AiScriptedHttp _http = new();
    private readonly AiKeyTexts _texts = new();
    private AiPolicyViewModel? _policy;

    public AiPolicyViewModel Policy => _policy ??= new AiPolicyViewModel(new AiHarnessClient(_http.Http, new AiHarnessClientOptions()), _texts);

    public IReadOnlyList<AiRecordedRequest> Requests => _http.Requests;

    public AiPolicyScenario WithPolicy(AiPolicyResponse policy)
    {
        _http.Answer("GET", AiPolicyFixture.PolicyPath, HttpStatusCode.OK, policy);
        return this;
    }

    public AiPolicyScenario WithPolicyForbidden()
    {
        _http.Answer("GET", AiPolicyFixture.PolicyPath, HttpStatusCode.Forbidden);
        return this;
    }

    public AiPolicyScenario WithPolicyNoAnswer()
    {
        _http.NoAnswer("GET", AiPolicyFixture.PolicyPath);
        return this;
    }

    public AiPolicyScenario WithAudit(int totalCount, params AiActionAuditResponse[] rows)
    {
        _http.Answer("GET", AiPolicyFixture.AuditPath, HttpStatusCode.OK, AiTestData.Paged(totalCount, rows));
        return this;
    }

    public AiPolicyScenario WithAuditNoAnswer()
    {
        _http.NoAnswer("GET", AiPolicyFixture.AuditPath);
        return this;
    }

    public AiPolicyScenario WithSaveAnswer(HttpStatusCode status, object? body = null)
    {
        _http.Answer("PUT", AiPolicyFixture.PolicyPath, status, body);
        return this;
    }

    public AiPolicyScenario WithSuspendAnswer(HttpStatusCode status, object? body = null)
    {
        _http.Answer("POST", $"{AiPolicyFixture.PolicyPath}/suspend", status, body);
        return this;
    }

    public AiPolicyScenario WithResumeNoAnswer()
    {
        _http.NoAnswer("POST", $"{AiPolicyFixture.PolicyPath}/resume");
        return this;
    }

    public async Task<AiPolicyScenario> ActAsync(Func<AiPolicyViewModel, Task> action)
    {
        await action(Policy);
        return this;
    }

    public AiPolicyScenario Act(Action<AiPolicyViewModel> action)
    {
        action(Policy);
        return this;
    }
}
