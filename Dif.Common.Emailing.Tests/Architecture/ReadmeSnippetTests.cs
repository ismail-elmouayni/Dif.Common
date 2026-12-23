namespace Dif.Common.Emailing.Tests.Architecture;

using System.Text.RegularExpressions;

/// <summary>Each code block of the README is a region of <c>SampleHost.cs</c>, so the documentation cannot drift from code that compiles.</summary>
public class ReadmeSnippetTests
{
    [Fact]
    public void Readme_WhenItQuotesTheSampleHost_ShouldMatchEveryRegion()
    {
        // Arrange
        var readme = Read("Dif.Common.Emailing", "README.md");
        var source = Read("Dif.Common.Emailing.Tests", "SampleHost.cs");

        // Act
        var regions = Regex.Matches(source, @"(?s)#region (snippet-[a-z]+)\n(.*?)\n[ ]*#endregion").ToDictionary(match => match.Groups[1].Value, match => Unindent(match.Groups[2].Value));
        var quotes = Regex.Matches(readme, @"(?s)<!-- snippet:(snippet-[a-z]+) -->\n```csharp\n(.*?)\n```").ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

        // Assert
        Assert.Multiple(
            () => Assert.NotEmpty(quotes),
            () => Assert.Equal(regions.OrderBy(region => region.Key), quotes.OrderBy(quote => quote.Key)));
    }

    private static string Read(string project, string file) =>
        File.ReadAllText(Path.Combine(EmailingArchitectureFixture.Root, project, file)).Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string Unindent(string code)
    {
        var lines = code.Split('\n');
        var indent = lines.Where(line => line.Length > 0).Min(line => line.Length - line.TrimStart().Length);
        return string.Join('\n', lines.Select(line => line.Length > 0 ? line[indent..] : line));
    }
}
