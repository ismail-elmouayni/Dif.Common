namespace Dif.Common.Auth.Front.Tests.Architecture;

using System.Text.RegularExpressions;
using Dif.Common.Auth.Front.Tests.Support;

/// <summary>Each code block of the two readmes is a region of the web sample, so the documentation cannot drift from code that compiles.</summary>
public sealed class FrontReadmeSnippetTests
{
    [Fact]
    public void Readmes_WhenTheyQuoteTheWebSample_ShouldMatchEveryRegion()
    {
        // Arrange
        var readmes = PackageSources.Read(PackageSources.Client, "README.md") + PackageSources.Read(PackageSources.Web, "README.md");
        var sample = PackageSources.Read(PackageSources.TestHost, "WebSample.cs");

        // Act
        var regions = Regex.Matches(sample, @"(?s)#region (snippet-[a-z-]+)\n(.*?)\n[ ]*#endregion").ToDictionary(match => match.Groups[1].Value, match => Unindent(match.Groups[2].Value));
        var quotes = Regex.Matches(readmes, @"(?s)<!-- snippet:(snippet-[a-z-]+) -->\n```csharp\n(.*?)\n```").ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

        // Assert
        Assert.Multiple(
            () => Assert.NotEmpty(quotes),
            () => Assert.Equal(regions.OrderBy(region => region.Key), quotes.OrderBy(quote => quote.Key)));
    }

    private static string Unindent(string code)
    {
        var lines = code.Split('\n');
        var indent = lines.Where(line => line.Length > 0).Min(line => line.Length - line.TrimStart().Length);
        return string.Join('\n', lines.Select(line => line.Length > 0 ? line[indent..] : line));
    }
}
