using Bunit;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Web.Components.Ui;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiStatusPillTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiStatusPill_WhenToneIsWarning_ShouldCarryTheLabelAndTheToneAsText_AC7_1()
    {
        var pill = _fixture.RenderComponent<AiStatusPill>(parameters => parameters
            .Add(p => p.Label, "Needs attention")
            .Add(p => p.Tone, AiTone.Warning));

        Assert.Multiple(
            () => Assert.Equal("Needs attention", pill.Find("span").TextContent),
            () => Assert.Equal("warning", pill.Find("span").GetAttribute("data-tone")));
    }

    [Fact]
    public void AiStatusPill_WhenNoToneGiven_ShouldReadAsMuted_AC7_1()
    {
        var pill = _fixture.RenderComponent<AiStatusPill>(parameters => parameters.Add(p => p.Label, "Not configured"));

        Assert.Equal("muted", pill.Find("span").GetAttribute("data-tone"));
    }
}
