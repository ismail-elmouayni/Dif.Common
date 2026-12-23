namespace Dif.Common.Auth.Front.Tests.Texts;

using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Bunit;
using Dif.Common.Auth.Contracts.Texts;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.Web.Components.Views;

/// <summary>The texts: complete in both languages, all used, and replaced by those of the host.</summary>
public sealed class AuthTextsTests : AccountViewContext
{
    private static readonly IReadOnlyList<string> _constants = typeof(AuthTextKeys).GetFields().Select(field => (string)field.GetValue(null)!).ToList();

    [Fact]
    public void Resources_WhenCompared_ShouldHoldTheDeclaredKeysInBothLanguages()
    {
        var french = Entries(CultureInfo.InvariantCulture);
        var english = Entries(CultureInfo.GetCultureInfo("en"));

        Assert.Multiple(
            () => Assert.Equal(_constants.Order(StringComparer.Ordinal), french.Keys.Order(StringComparer.Ordinal)),
            () => Assert.Equal(_constants.Order(StringComparer.Ordinal), english.Keys.Order(StringComparer.Ordinal)),
            () => Assert.DoesNotContain(french.Concat(english), entry => string.IsNullOrWhiteSpace(entry.Value)),
            () => Assert.All(french, entry => Assert.Equal(Placeholders(entry.Value), Placeholders(english[entry.Key]))));
    }

    [Fact]
    public void Keys_WhenScanned_ShouldAllBeUsedByThePackages()
    {
        var code = string.Join('\n', new[] { PackageSources.Core, PackageSources.Web }.SelectMany(PackageSources.Sources).Select(source => source.Text));

        var unused = typeof(AuthTextKeys).GetFields().Select(field => field.Name).Where(name => !Regex.IsMatch(code, $@"\bAuthTextKeys\.{name}\b"));

        Assert.Empty(unused);
    }

    [Fact]
    public void Views_WhenScanned_ShouldHoldNoTextOfTheirOwn()
    {
        // An accented letter outside a comment is a French text that escaped the resources.
        var offenders = PackageSources.Matching(PackageSources.Web, "[àâéèêëîïôùûç]").Where(match => !match.Contains(".js", StringComparison.Ordinal));

        Assert.Empty(offenders);
    }

    [Fact]
    public void View_WhenHostReplacesTexts_ShouldShowThemAlsoInTheValidation()
    {
        // Arrange
        Options.Texts.AdditionalResources.Add(new ResourceManager("Dif.Common.Auth.Front.Tests.Texts.HostTexts", typeof(AuthTextsTests).Assembly));
        var cut = RenderComponent<RegistrationView>();

        // Act
        cut.Find("form").Submit();

        // Assert
        Assert.Multiple(
            () => Assert.Equal("Rejoindre l'application", cut.Find("h1").TextContent),
            () => Assert.Equal("Votre adresse ?", cut.FindAll(".validation-message")[0].TextContent),
            () => Assert.Equal("Créer mon compte", cut.Find("button[type=submit]").TextContent));
    }

    [Fact]
    public void View_WhenLanguageIsEnglish_ShouldShowEnglishAlsoInTheValidation()
    {
        // Arrange
        Options.Texts.Culture = CultureInfo.GetCultureInfo("en");
        var cut = RenderComponent<RegistrationView>();

        // Act
        cut.Find("form").Submit();

        // Assert
        Assert.Multiple(
            () => Assert.Equal("Create an account", cut.Find("h1").TextContent),
            () => Assert.Equal("The email address is required.", cut.FindAll(".validation-message")[0].TextContent));
    }

    private static Dictionary<string, string> Entries(CultureInfo culture) =>
        AuthTexts.PackageResources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);

    private static IEnumerable<string> Placeholders(string text) => Regex.Matches(text, @"\{\d\}").Select(match => match.Value).Order(StringComparer.Ordinal);
}
