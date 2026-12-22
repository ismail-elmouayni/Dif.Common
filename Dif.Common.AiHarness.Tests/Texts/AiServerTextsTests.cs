using System.Globalization;
using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Application.Texts;

namespace Dif.Common.AiHarness.Tests.Texts;

/// <summary>
/// The server texts: the French default, the English culture, the completeness and placeholders of the two files, the default culture when no request
/// culture applies, and the notices, failures, tool errors, prompt rules and MCP refusals that resolve through them.
/// </summary>
public sealed class AiServerTextsTests
{
    private readonly AiServerTextsFixture _fixture = new();

    [Fact]
    public void Get_WhenFrenchAndEnglishAreCompared_ShouldHaveTheSameKeys()
    {
        // Act
        var french = _fixture.ResourceSet(AiServerTextsFixture.French).Keys.ToHashSet(StringComparer.Ordinal);
        var english = _fixture.ResourceSet(AiServerTextsFixture.English).Keys.ToHashSet(StringComparer.Ordinal);

        // Assert
        Assert.Multiple(
            () => Assert.NotEmpty(french),
            () => Assert.Empty(french.Except(english)),
            () => Assert.Empty(english.Except(french)));
    }

    [Fact]
    public void Get_WhenFrenchAndEnglishAreCompared_ShouldHaveTheSamePlaceholders()
    {
        // Arrange
        var french = _fixture.ResourceSet(AiServerTextsFixture.French);
        var english = _fixture.ResourceSet(AiServerTextsFixture.English);

        // Act
        var mismatched = french.Keys
            .Where(key => PlaceholderCount(french[key]) != PlaceholderCount(english[key]))
            .ToArray();

        // Assert
        Assert.Empty(mismatched);
    }

    [Fact]
    public void Get_WhenCultureIsUnknown_ShouldFallBackToFrench()
    {
        // Act
        var unknown = _fixture.Text("Notice.Stopped", new CultureInfo("de-DE"));
        var french = _fixture.Text("Notice.Stopped", AiServerTextsFixture.French);
        var english = _fixture.Text("Notice.Stopped", AiServerTextsFixture.English);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(french, unknown),
            () => Assert.NotEqual(french, english));
    }

    [Fact]
    public void Get_WhenProviderFailure_ShouldFollowTheCultureAndNeverCarryAKey()
    {
        // Act
        var french = _fixture.Text("Provider.Auth", AiServerTextsFixture.French);
        var english = _fixture.Text("Provider.Auth", AiServerTextsFixture.English);

        // Assert
        Assert.Multiple(
            () => Assert.DoesNotContain("sk-", english, StringComparison.Ordinal),
            () => Assert.NotEqual(french, english),
            () => Assert.Equal(AiProviderFailures.Message(AiProviderErrorKind.Other), _fixture.Text("Provider.Other")));
    }

    [Fact]
    public void Get_WhenNoRequestCultureApplies_ShouldUseTheDefaultCulture()
    {
        // Act
        var shipped = _fixture.InUiCulture(CultureInfo.InvariantCulture, () => _fixture.Text("Notice.Stopped"));
        var english = _fixture.WithDefaultCulture("en", () =>
            _fixture.InUiCulture(CultureInfo.InvariantCulture, () => _fixture.Text("Notice.Stopped")));
        var requestEnglish = _fixture.InUiCulture(AiServerTextsFixture.English, () => _fixture.Text("Notice.Stopped"));

        // Assert
        Assert.Multiple(
            () => Assert.Equal(_fixture.Text("Notice.Stopped", AiServerTextsFixture.French), shipped),
            () => Assert.Equal(_fixture.Text("Notice.Stopped", AiServerTextsFixture.English), english),
            () => Assert.Equal(_fixture.Text("Notice.Stopped", AiServerTextsFixture.English), requestEnglish));
    }

    [Fact]
    public void AiChatNotices_WhenRead_ShouldResolveFromTheResources()
    {
        // Act
        var notice = AiChatNotices.Stopped;

        // Assert
        Assert.Multiple(
            () => Assert.False(string.IsNullOrWhiteSpace(notice)),
            () => Assert.Equal(_fixture.Text("Notice.Stopped"), notice));
    }

    [Fact]
    public void ChatFailures_WhenCultureIsFrenchOrEnglish_ShouldUseTheMatchingText()
    {
        // Act
        var french = _fixture.ConversationNotFound(AiServerTextsFixture.French);
        var english = _fixture.ConversationNotFound(AiServerTextsFixture.English);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(_fixture.Text("Failure.ConversationNotFound", AiServerTextsFixture.French), french),
            () => Assert.Equal(_fixture.Text("Failure.ConversationNotFound", AiServerTextsFixture.English), english),
            () => Assert.NotEqual(french, english));
    }

    [Fact]
    public void ToolError_WhenResultTooLarge_ShouldFormatTheLimitInTheCulture()
    {
        // Act
        var french = _fixture.ResultTooLarge(AiServerTextsFixture.French, 1200);
        var english = _fixture.ResultTooLarge(AiServerTextsFixture.English, 1200);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("1200", french, StringComparison.Ordinal),
            () => Assert.Contains("1200", english, StringComparison.Ordinal),
            () => Assert.StartsWith("Résultat trop volumineux", french, StringComparison.Ordinal),
            () => Assert.StartsWith("The result is too large", english, StringComparison.Ordinal));
    }

    [Fact]
    public void McpRefusal_WhenRequestCultureIsEnglish_ShouldStillUseTheDefaultCulture()
    {
        // Act
        var refusal = _fixture.McpRefusal("mcp_not_allowed", AiServerTextsFixture.English);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(_fixture.Text("Mcp.Refusal.PolicyMcpNotAllowed", AiServerTextsFixture.French), refusal),
            () => Assert.Contains("organisation", refusal, StringComparison.Ordinal));
    }

    [Fact]
    public void McpRefusal_WhenDefaultCultureIsEnglish_ShouldWriteTheRefusalInEnglish()
    {
        // Act
        var refusal = _fixture.WithDefaultCulture("en", () => _fixture.McpRefusal("rate_limited", AiServerTextsFixture.French));

        // Assert
        Assert.Multiple(
            () => Assert.StartsWith("Too many calls to the server", refusal, StringComparison.Ordinal),
            () => Assert.Contains("60 seconds", refusal, StringComparison.Ordinal));
    }

    private static int PlaceholderCount(string text) => text.Split("{0}").Length - 1;
}
