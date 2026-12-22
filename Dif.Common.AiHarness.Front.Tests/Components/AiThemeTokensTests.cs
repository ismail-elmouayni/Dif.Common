namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>The theme of the screens is made of tokens: light and dark themes both define them, and keyboard focus stays visible.</summary>
public sealed class AiThemeTokensTests : IClassFixture<AiStylesheetFixture>
{
    private readonly AiStylesheetFixture _stylesheet;

    public AiThemeTokensTests(AiStylesheetFixture stylesheet) => _stylesheet = stylesheet;

    [Fact]
    public void Stylesheet_WhenLoaded_ShouldDefineTokensForTheLightAndDarkThemes_AC7_3()
    {
        var css = _stylesheet.Css;

        Assert.Multiple(
            () => Assert.Contains("--aih-", css, StringComparison.Ordinal),
            () => Assert.Contains("@media (prefers-color-scheme: dark)", css, StringComparison.Ordinal),
            () => Assert.Contains("[data-theme=\"dark\"]", css, StringComparison.Ordinal),
            () => Assert.Contains("[data-theme=\"light\"]", css, StringComparison.Ordinal));
    }

    [Fact]
    public void Stylesheet_WhenLoaded_ShouldKeepAVisibleFocusRing_AC7()
    {
        Assert.Contains(":focus-visible", _stylesheet.Css, StringComparison.Ordinal);
    }
}
