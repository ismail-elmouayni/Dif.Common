using System.Net;
using Bunit;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Views;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiActionConfirmViewTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiActionConfirmView_WhenRendered_ShouldShowTheConfirmationCardOfTheAction_AC7_1()
    {
        _fixture.Http.Answer("GET", AiTestData.TenantPath($"/actions/{AiTestData.ActionId:D}"), HttpStatusCode.OK, AiTestData.Action(requiresAttestation: true));

        var view = _fixture.RenderComponent<AiActionConfirmView>(parameters => parameters
            .Add(p => p.TenantId, AiTestData.Tenant)
            .Add(p => p.ActionId, AiTestData.ActionId));

        view.WaitForAssertion(() => Assert.NotEmpty(view.FindAll("[data-testid='aih-confirm-approve']")));
        Assert.Single(view.FindAll(".aih-confirm-page"));
    }
}
