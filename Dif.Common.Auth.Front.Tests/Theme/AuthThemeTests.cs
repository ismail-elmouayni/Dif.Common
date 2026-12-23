namespace Dif.Common.Auth.Front.Tests.Theme;

using System.Text.RegularExpressions;
using Dif.Common.Auth.Front.Tests.Support;

/// <summary>The default look equals the one of the AI harness package. Both files are read from the repository, so no reference joins the packages.</summary>
public sealed class AuthThemeTests
{
    private static readonly string _auth = PackageSources.Read(PackageSources.Web, "wwwroot", "auth.css");
    private static readonly string _harness = PackageSources.Read("Dif.Common.AiHarness.Web", "wwwroot", "aih.css");

    [Theory]
    [InlineData(":where(:root) {")]
    [InlineData(":where(:root:not([data-theme=\"light\"])) {")]
    [InlineData(":where([data-theme=\"dark\"]) {")]
    public void Values_WhenComparedWithTheHarness_ShouldBeEqual(string block)
    {
        var auth = Declarations(_auth, "auth", block);
        var harness = Declarations(_harness, "aih", block);

        Assert.Multiple(
            () => Assert.NotEmpty(auth),
            () => Assert.All(auth, value => Assert.Equal(harness.GetValueOrDefault(value.Key), value.Value)),
            () => Assert.Equal(harness.Keys.Intersect(Declarations(_auth, "auth", ":where(:root) {").Keys).Order(), auth.Keys.Order()));
    }

    [Fact]
    public void Properties_WhenUsed_ShouldAllBeDeclared()
    {
        var declared = Declarations(_auth, "auth", ":where(:root) {").Keys;
        var used = Regex.Matches(_auth, @"var\(--auth-([\w-]+)\)").Select(match => match.Groups[1].Value).Distinct();

        Assert.Equal(declared.Order(), used.Order());
    }

    [Fact]
    public void PasswordField_WhenHostHasNoTokens_ShouldFindEveryValueInTheDefaultStyles()
    {
        var field = PackageSources.Read(PackageSources.Web, "Components", "PasswordField.razor.css");

        var missing = Regex.Matches(field, @"var\((--[\w-]+)\)").Select(match => match.Groups[1].Value).Distinct().Where(name => !_auth.Contains($"    {name}:", StringComparison.Ordinal));

        Assert.Empty(missing);
    }

    private static Dictionary<string, string> Declarations(string css, string prefix, string block)
    {
        var start = css.IndexOf(block, StringComparison.Ordinal);
        Assert.True(start >= 0, $"The block {block} is missing.");
        return Regex.Matches(css[start..css.IndexOf('}', start)], $@"--{prefix}-([\w-]+):\s*([^;]+);").ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
    }
}
