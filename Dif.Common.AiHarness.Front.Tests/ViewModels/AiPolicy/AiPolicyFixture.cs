using System.Net;
using System.Text.Json;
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

    public static AiActionAuditResponse AuditRow(Guid? userId = null) => new(
        Guid.NewGuid(),
        userId ?? Guid.NewGuid(),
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
    private Func<Guid, CancellationToken, Task<IReadOnlyDictionary<Guid, string>>>? _listMemberNames;
    private AiPolicyViewModel? _policy;

    public AiPolicyViewModel Policy => _policy ??= new AiPolicyViewModel(new AiHarnessClient(_http.Http, new AiHarnessClientOptions()), _texts, _listMemberNames);

    /// <summary>How many times the names of the members were asked for.</summary>
    public int MemberNameReads { get; private set; }

    /// <summary>The body of the policy the form sent.</summary>
    public UpdateAiPolicyRequest Sent => JsonSerializer.Deserialize<UpdateAiPolicyRequest>(
        _http.RequestsTo("PUT", AiPolicyFixture.PolicyPath)[^1].Body!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    /// <summary>Loads the policy, then applies the changes of the test to the form.</summary>
    public async Task<AiPolicyScenario> LoadedAsync(params Action<AiPolicyViewModel>[] changes)
    {
        await Policy.LoadAsync(AiTestData.Tenant);
        foreach (var change in changes)
        {
            change(Policy);
        }

        return this;
    }

    public AiPolicyScenario WithMemberNames(params (Guid Id, string Name)[] names) => WithMemberNames(
        () => Task.FromResult<IReadOnlyDictionary<Guid, string>>(names.ToDictionary(member => member.Id, member => member.Name)));

    public AiPolicyScenario WithMemberNamesFailing() => WithMemberNames(() => throw new InvalidOperationException("The members could not be read."));

    private AiPolicyScenario WithMemberNames(Func<Task<IReadOnlyDictionary<Guid, string>>> read)
    {
        _listMemberNames = (_, _) =>
        {
            MemberNameReads++;
            return read();
        };
        return this;
    }

    public AiPolicyScenario WithAuditAfter(Task gate, params AiActionAuditResponse[] rows)
    {
        _http.AnswerAfter("GET", AiPolicyFixture.AuditPath, HttpStatusCode.OK, gate, AiTestData.Paged(rows.Length, rows));
        return this;
    }

    public AiPolicyScenario WithSaveAnswerAfter(Task gate, AiPolicyResponse policy)
    {
        _http.AnswerAfter("PUT", AiPolicyFixture.PolicyPath, HttpStatusCode.OK, gate, policy);
        return this;
    }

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

    /// <summary>The form in conflict: loaded, the assistant switched off, and the save refused because the policy changed in the meantime.</summary>
    public async Task<AiPolicyScenario> InConflictAsync()
    {
        await WithSaveAnswer(HttpStatusCode.Conflict).LoadedAsync(policy => policy.Enabled = false);
        return await ActAsync(policy => policy.SaveAsync());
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
