using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Web.Components.Shared.Connections;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class LocalAiInfoCardTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void LocalAiInfoCard_WhenNoStatusYet_ShouldShowUnverifiedFieldsAndNoKeyField_AC3_5()
    {
        var card = _fixture.RenderComponent<LocalAiInfoCard>();

        Assert.Multiple(
            () => Assert.NotNull(card.Find("[data-testid='aih-local-card']")),
            () => Assert.Empty(card.FindAll("input")),
            () => Assert.Single(card.FindAll("h3")));
    }

    [Fact]
    public void LocalAiInfoCard_WhenStatusIsProvisional_ShouldFlagItAndShowTheModelIdentity_AC3_5()
    {
        var status = new LocalAiStatusResponse(
            Offered: true, State: "Ready", Message: "ok", ServiceReachable: true, ModelReady: true,
            ModelId: "local-model", ModelVersion: "1.0", Quantization: "q4", Engine: "engine", Provisional: true,
            EvaluationMode: false, Compatible: true, CheckedAt: DateTimeOffset.UnixEpoch);

        var card = _fixture.RenderComponent<LocalAiInfoCard>(parameters => parameters.Add(p => p.Status, status));

        Assert.Multiple(
            () => Assert.NotNull(card.Find("[data-testid='aih-local-provisional']")),
            () => Assert.Contains("local-model", card.Find("[data-testid='aih-local-model']").TextContent, StringComparison.Ordinal));
    }
}
