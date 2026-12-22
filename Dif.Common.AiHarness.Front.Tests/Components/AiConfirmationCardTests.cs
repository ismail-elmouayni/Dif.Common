using System.Net;
using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Chat;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiConfirmationCardTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private static string ActionPath => AiTestData.TenantPath($"/actions/{AiTestData.ActionId:D}");

    private IRenderedComponent<AiConfirmationCard> Render() =>
        _fixture.RenderComponent<AiConfirmationCard>(parameters => parameters
            .Add(p => p.TenantId, AiTestData.Tenant)
            .Add(p => p.ActionId, AiTestData.ActionId));

    [Fact]
    public void AiConfirmationCard_WhenAwaitingAndAttestationRequired_ShouldKeepApproveDisabledUntilTicked()
    {
        _fixture.Http.Answer("GET", ActionPath, HttpStatusCode.OK, AiTestData.Action(requiresAttestation: true));

        var card = Render();

        card.WaitForAssertion(() => Assert.True(card.Markup.Contains("aih-confirm-approve"), card.Markup));
        Assert.NotNull(card.Find("[data-testid='aih-confirm-approve']").GetAttribute("disabled"));

        card.Find("[data-testid='aih-attest']").Change(true);

        Assert.Null(card.Find("[data-testid='aih-confirm-approve']").GetAttribute("disabled"));
    }

    [Fact]
    public void AiConfirmationCard_WhenAlreadyDecided_ShouldOfferNoDecision()
    {
        _fixture.Http.Answer("GET", ActionPath, HttpStatusCode.OK, AiTestData.Action(status: "Succeeded"));

        var card = Render();

        card.WaitForAssertion(() => Assert.NotEmpty(card.FindAll("h3")));
        Assert.Multiple(
            () => Assert.Empty(card.FindAll("[data-testid='aih-confirm-approve']")),
            () => Assert.Empty(card.FindAll("[data-testid='aih-confirm-refuse']")));
    }

    [Fact]
    public void AiConfirmationCard_WhenLoadFails_ShouldAnnounceTheLoadErrorAsAlert()
    {
        _fixture.Http.Answer("GET", ActionPath, HttpStatusCode.NotFound, new { message = "Introuvable." });

        var card = Render();

        card.WaitForAssertion(() => Assert.NotEmpty(card.FindAll("[role='alert']")));
        Assert.Equal("confirm.loadError", card.Find("[role='alert']").TextContent);
    }
}
