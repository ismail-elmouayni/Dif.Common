using System.Net;
using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Policy;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiPolicyViewTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private void ScriptPolicy(params AiPolicyRuleDto[] rules)
    {
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/policy"), HttpStatusCode.OK, AiTestData.Policy(true, null, ["Anthropic"], rules));
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/mcp/connections"), HttpStatusCode.OK, AiTestData.Paged<McpConnectionResponse>(0));
        _fixture.Http.Answer("GET", "/ai/providers", HttpStatusCode.OK, new[] { AiTestData.AnthropicInfo() });
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions"), HttpStatusCode.OK, AiTestData.Paged<AiActionAuditResponse>(0));
    }

    [Fact]
    public void AiPolicyView_WhenCallerIsNotAdministrator_ShouldExplainTheForbiddenAccess()
    {
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/policy"), HttpStatusCode.Forbidden, new { message = "Interdit." });

        var view = _fixture.RenderComponent<AiPolicyView>(parameters => parameters.Add(p => p.TenantId, AiTestData.Tenant));

        view.WaitForAssertion(() => Assert.NotEmpty(view.FindAll("[data-testid='aih-policy-forbidden']")));
        Assert.Equal("policy.forbidden", view.Find("[data-testid='aih-policy-forbidden'] p").TextContent);
    }

    [Fact]
    public void AiPolicyView_WhenAlwaysConfirmedLevel_ShouldLockTheAllowedChoice()
    {
        ScriptPolicy(AiTestData.Rule("Bank", "Validate", "RequireConfirmation"));

        var view = _fixture.RenderComponent<AiPolicyView>(parameters => parameters.Add(p => p.TenantId, AiTestData.Tenant));

        view.WaitForAssertion(() => Assert.NotEmpty(view.FindAll("[data-testid='aih-rights-grid']")));
        var allowed = view.FindAll("input[type='radio'][value='Allowed']");
        Assert.Multiple(
            () => Assert.Single(allowed),
            () => Assert.NotNull(allowed[0].GetAttribute("disabled")));
    }

    [Fact]
    public void AiPolicyView_WhenLoaded_ShouldOfferSuspendAndTheActionLogTitle()
    {
        ScriptPolicy(AiTestData.Rule("Bank", "Read", "Forbidden"));

        var view = _fixture.RenderComponent<AiPolicyView>(parameters => parameters.Add(p => p.TenantId, AiTestData.Tenant));

        view.WaitForAssertion(() => Assert.NotEmpty(view.FindAll("[data-testid='aih-suspend']")));
        Assert.Contains("policy.actions", view.Markup);
    }
}
