using Dif.Common.AiHarness.Tests.Architecture;

namespace Dif.Common.AiHarness.Tests.Readme;

/// <summary>
/// Reads the package readme and the test host sources. A readme snippet is the block between <c>&lt;!-- snippet:NAME --&gt;</c> and
/// <c>&lt;!-- endsnippet --&gt;</c>; the matching test host region is <c>#region NAME</c> in any <c>.cs</c> file of the test host.
/// </summary>
public sealed class ReadmeSnippetFixture
{
    private const string _snippetStart = "<!-- snippet:";
    private const string _snippetEnd = "<!-- endsnippet -->";
    private const string _fence = "```";

    public static readonly string ReadmePath = Path.Combine(HarnessArchitectureFixture.Root, "Dif.Common.AiHarness", "README.md");

    public static readonly string TestHostPath = Path.Combine(HarnessArchitectureFixture.Root, "Dif.Common.AiHarness.TestHost");

    private readonly string[] _readme = File.ReadAllLines(ReadmePath);

    public ReadmeSnippetScenario ReadmeSnippets() => new(this);

    /// <summary>The readme lines.</summary>
    public IReadOnlyList<string> ReadmeLines => _readme;

    /// <summary>The names of the snippets the readme declares, in order.</summary>
    public IReadOnlyList<string> SnippetNames() =>
        _readme.Where(line => line.TrimStart().StartsWith(_snippetStart, StringComparison.Ordinal))
            .Select(line => line.Trim()[_snippetStart.Length..].TrimEnd(' ', '-', '>'))
            .ToList();

    /// <summary>The names of the <c>#region snippet-*</c> blocks of the test host.</summary>
    public IReadOnlyList<string> TestHostRegionNames() =>
        TestHostFiles()
            .SelectMany(File.ReadAllLines)
            .Where(line => line.TrimStart().StartsWith("#region snippet-", StringComparison.Ordinal))
            .Select(line => line.Trim()["#region ".Length..])
            .ToList();

    /// <summary>The code lines of a readme snippet, or null when the readme has no complete block with that name.</summary>
    public IReadOnlyList<string>? ReadmeSnippet(string name)
    {
        var start = Array.FindIndex(_readme, line => line.Trim() == $"{_snippetStart}{name} -->");
        if (start < 0)
        {
            return null;
        }

        var open = Array.FindIndex(_readme, start + 1, line => line.TrimStart().StartsWith(_fence, StringComparison.Ordinal));
        if (open < 0)
        {
            return null;
        }

        var close = Array.FindIndex(_readme, open + 1, line => line.Trim() == _fence);
        if (close < 0 || close + 1 >= _readme.Length || _readme[close + 1].Trim() != _snippetEnd)
        {
            return null;
        }

        return _readme[(open + 1)..close];
    }

    /// <summary>The code lines of a test host region, or null when no file of the test host declares it.</summary>
    public IReadOnlyList<string>? TestHostRegion(string name)
    {
        foreach (var file in TestHostFiles())
        {
            var lines = File.ReadAllLines(file);
            var start = Array.FindIndex(lines, line => line.Trim() == $"#region {name}");
            if (start < 0)
            {
                continue;
            }

            var end = Array.FindIndex(lines, start + 1, line => line.Trim() == "#endregion");
            return end < 0 ? null : lines[(start + 1)..end];
        }

        return null;
    }

    /// <summary>The lines of the readme, with the code of every snippet dedented and trailing spaces removed (the comparison form).</summary>
    public static IReadOnlyList<string> Normalize(IEnumerable<string> lines)
    {
        var list = lines.Select(line => line.TrimEnd()).ToList();
        var indent = list.Where(line => line.Length > 0)
            .Select(line => line.Length - line.TrimStart().Length)
            .DefaultIfEmpty(0)
            .Min();
        return list.Select(line => line.Length >= indent ? line[indent..] : line.TrimStart()).ToList();
    }

    private static IEnumerable<string> TestHostFiles() =>
        Directory.EnumerateFiles(TestHostPath, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));
}

/// <summary>The fluent entry for the snippet checks: the readme and the test host, then the comparisons the test asserts on.</summary>
public sealed class ReadmeSnippetScenario(ReadmeSnippetFixture fixture)
{
    /// <summary>The readme snippet with the name, in comparison form (null when missing).</summary>
    public IReadOnlyList<string>? ReadmeSnippet(string name) =>
        fixture.ReadmeSnippet(name) is { } lines ? ReadmeSnippetFixture.Normalize(lines) : null;

    /// <summary>The test host region with the name, in comparison form (null when missing).</summary>
    public IReadOnlyList<string>? TestHostRegion(string name) =>
        fixture.TestHostRegion(name) is { } lines ? ReadmeSnippetFixture.Normalize(lines) : null;

    /// <summary>The snippet names declared in the readme.</summary>
    public IReadOnlyList<string> SnippetNames() => fixture.SnippetNames();

    /// <summary>The <c>#region snippet-*</c> names of the test host.</summary>
    public IReadOnlyList<string> TestHostRegionNames() => fixture.TestHostRegionNames();

    /// <summary>The readme text, joined.</summary>
    public string ReadmeText() => string.Join('\n', fixture.ReadmeLines);

    /// <summary>The readme headings (lines starting with <c>#</c>), without the marks.</summary>
    public IReadOnlyList<string> Headings() =>
        fixture.ReadmeLines.Where(line => line.StartsWith('#')).Select(line => line.TrimStart('#', ' ').TrimEnd()).ToList();
}
