using Dif.Common.AiHarness.Client.Texts;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiTextKeysTests
{
    private readonly AiTextKeysFixture _fixture = new();

    [Fact]
    public void KeysReferencedByScreens_ShouldExistInFrenchAndEnglish()
    {
        var referenced = _fixture.KeysReferencedByScreens();
        var french = _fixture.ResourceKeys("AiTexts.resx").ToHashSet(StringComparer.Ordinal);
        var english = _fixture.ResourceKeys("AiTexts.en.resx").ToHashSet(StringComparer.Ordinal);
        var missingFrench = referenced.Where(key => !french.Contains(key)).ToList();
        var missingEnglish = referenced.Where(key => !english.Contains(key)).ToList();

        Assert.Multiple(
            () => Assert.NotEmpty(referenced),
            () => Assert.Empty(missingFrench),
            () => Assert.Empty(missingEnglish));
    }

    [Fact]
    public void ResourceFiles_ShouldHaveTheSameKeysInEveryCulture()
    {
        var french = _fixture.ResourceKeys("AiTexts.resx");
        var english = _fixture.ResourceKeys("AiTexts.en.resx");

        Assert.Multiple(
            () => Assert.Empty(french.Except(english)),
            () => Assert.Empty(english.Except(french)),
            () => Assert.Equal(french.Count, french.Distinct().Count()));
    }

    [Fact]
    public void PackageTexts_WhenKeyIsMissing_ShouldAnswerTheKeyItself()
    {
        var texts = new AiTexts(new AiClientTextOptions());

        Assert.Equal("no.such.key", texts["no.such.key"]);
    }
}
