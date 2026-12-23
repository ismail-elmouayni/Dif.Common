namespace Dif.Common.Auth.Front.Tests.Views;

using Bunit;

/// <summary>
/// <c>PasswordField</c>: the show/hide toggle keeps its accessible name and state, and both
/// eye states come from sprite symbols, decorative, with no copied path data.
/// </summary>
public sealed class PasswordFieldTests : IDisposable
{
    private readonly PasswordFieldFixture _fixture = new();

    [Fact]
    public void PasswordField_WhenRendered_ShouldKeepToggleAccessibilityAttributes_AC9()
    {
        // Arrange & Act
        var cut = _fixture.Render();

        // Assert
        var toggle = cut.Find("button[data-password-toggle]");
        Assert.Multiple(
            () => Assert.Equal("button", toggle.TagName, ignoreCase: true),
            () => Assert.Equal("button", toggle.GetAttribute("type")),
            () => Assert.Equal("Afficher le mot de passe", toggle.GetAttribute("aria-label")),
            () => Assert.Equal(PasswordFieldFixture.InputId, toggle.GetAttribute("aria-controls")),
            () => Assert.Equal("false", toggle.GetAttribute("aria-pressed")));
    }

    [Fact]
    public void PasswordField_WhenRendered_ShouldUseSpriteSymbolsForBothEyeStates_AC9()
    {
        // Arrange & Act
        var cut = _fixture.Render();

        // Assert
        Assert.Multiple(
            () => Assert.Equal("icons/sprite.svg#icon-eye-closed", cut.Find("button .password-eye-closed use").GetAttribute("href")),
            () => Assert.Equal("icons/sprite.svg#icon-eye-open", cut.Find("button .password-eye-open use").GetAttribute("href")));
    }

    [Fact]
    public void PasswordField_WhenRendered_ShouldHideEveryEyeIconFromAssistiveTechnology_AC10()
    {
        // Arrange & Act
        var cut = _fixture.Render();

        // Assert
        var icons = cut.FindAll("button svg");
        Assert.Multiple(
            () => Assert.Equal(2, icons.Count),
            () => Assert.All(icons, icon => Assert.Equal("true", icon.GetAttribute("aria-hidden"))));
    }

    [Fact]
    public void PasswordField_WhenRendered_ShouldNotCopyPathData_AC10()
    {
        // Arrange & Act
        var cut = _fixture.Render();

        // Assert
        Assert.DoesNotContain("<path", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void PasswordField_WhenHostHasNoIcons_ShouldDrawTwoDecorativePackageIcons()
    {
        // Arrange & Act
        var cut = _fixture.RenderWithPackageIcons();

        // Assert
        var icons = cut.FindAll("button svg");
        Assert.Multiple(
            () => Assert.Equal(2, icons.Count),
            () => Assert.All(icons, icon => Assert.Equal("true", icon.GetAttribute("aria-hidden"))),
            () => Assert.NotEqual(icons[0].InnerHtml, icons[1].InnerHtml));
    }

    public void Dispose() => _fixture.Dispose();
}
