using System.Globalization;

namespace Dif.Common.AiHarness.Front.Tests.Texts;

/// <summary>The texts service: the French default, the English culture, the parity of the two shipped files and the host override.</summary>
public sealed class AiTextsTests
{
    private readonly AiTextsFixture _fixture = new();

    [Fact]
    public void PackageResources_WhenCompared_ShouldHaveTheSameKeysInFrenchAndEnglish()
    {
        var french = _fixture.KeysOf(CultureInfo.InvariantCulture);
        var english = _fixture.KeysOf(AiTextsFixture.English);

        Assert.Multiple(
            () => Assert.NotEmpty(french),
            () => Assert.Empty(french.Except(english)),
            () => Assert.Empty(english.Except(french)));
    }

    [Fact]
    public void Get_WhenEnglishCulture_ShouldReturnTheEnglishText()
    {
        var texts = _fixture.CreateTexts();

        var english = texts.Get("chat.title", AiTextsFixture.English);
        var french = texts.Get("chat.title", AiTextsFixture.French);

        Assert.Multiple(
            () => Assert.Equal("AI assistant", english),
            () => Assert.Equal("Assistant IA", french));
    }

    [Fact]
    public void Get_WhenCultureIsNotShipped_ShouldFallBackToFrench()
    {
        var texts = _fixture.CreateTexts();

        Assert.Equal(
            texts.Get("chat.model", AiTextsFixture.French),
            texts.Get("chat.model", CultureInfo.GetCultureInfo("de-DE")));
    }

    [Fact]
    public void Get_WhenHostResourceDefinesTheKey_ShouldReturnTheHostText()
    {
        var texts = _fixture.CreateTexts(options => options.AddResources(AiTextsFixture.HostResources));

        Assert.Multiple(
            () => Assert.Equal(AiTextsFixture.HostCloseText, texts.Get("common.close", AiTextsFixture.French)),
            () => Assert.Equal("Assistant IA", texts.Get("chat.title", AiTextsFixture.French)));
    }

    [Fact]
    public void Get_WhenKeyIsUnknown_ShouldReturnTheKeyItself()
    {
        var texts = _fixture.CreateTexts();

        Assert.Equal("does.not.exist", texts.Get("does.not.exist", AiTextsFixture.French));
    }

    [Fact]
    public void Get_WhenHostResourceHasNoKey_ShouldKeepThePackageText()
    {
        var texts = _fixture.CreateTexts(options => options.AddResources(AiTextsFixture.HostResources));

        Assert.Equal(
            _fixture.CreateTexts().Get("chat.send", AiTextsFixture.French),
            texts.Get("chat.send", AiTextsFixture.French));
    }
}
