using Bunit;
using Dif.Common.AiHarness.Web.Components.Ui;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiIconTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiIcon_WhenRendered_ShouldBeHiddenFromAssistiveTechnologyAndPointAtItsSymbol_AC7_3()
    {
        var icon = _fixture.RenderComponent<AiIcon>(parameters => parameters.Add(p => p.Name, "user"));

        Assert.Multiple(
            () => Assert.Equal("true", icon.Find("svg").GetAttribute("aria-hidden")),
            () => Assert.Contains("aih-sprite.svg#aih-user", icon.Find("use").GetAttribute("href"), StringComparison.Ordinal));
    }
}
