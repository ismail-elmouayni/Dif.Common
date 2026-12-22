using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Dif.Common.AiHarness.Tests.Architecture;

/// <summary>
/// Reads the harness projects of the repository (csproj references, central package versions, source lines) for the architecture tests. The
/// repository root is the folder that holds <c>Dif.Common.sln</c>, found from the test binaries.
/// </summary>
public sealed class HarnessArchitectureFixture
{
    public static readonly string Root = FindRoot();

    public static readonly string[] ProductionProjects =
    [
        "Dif.Common.AiHarness.Contracts",
        "Dif.Common.AiHarness",
        "Dif.Common.AiHarness.Client",
        "Dif.Common.AiHarness.Web",
        "Dif.Common.AiHarness.Testing",
        "Dif.Common.AiHarness.TestHost",
    ];

    public static readonly string[] TestProjects = ["Dif.Common.AiHarness.Tests", "Dif.Common.AiHarness.Front.Tests"];

    private static readonly string[] _sourceExtensions = [".cs", ".razor", ".resx"];

    /// <summary>The csproj of a harness project, parsed.</summary>
    public XDocument Csproj(string project) => XDocument.Load(Path.Combine(Root, project, project + ".csproj"));

    /// <summary>The names of the projects a harness project references (the file names without extension).</summary>
    public IReadOnlyList<string> ProjectReferences(string project) =>
        Csproj(project).Descendants("ProjectReference")
            .Select(element => Path.GetFileNameWithoutExtension(element.Attribute("Include")!.Value.Replace('\\', '/')))
            .ToList();

    /// <summary>The package names a harness project references.</summary>
    public IReadOnlyList<string> PackageReferences(string project) =>
        Csproj(project).Descendants("PackageReference").Select(element => element.Attribute("Include")!.Value).ToList();

    /// <summary>The package names that have a central version in <c>Directory.Packages.props</c>.</summary>
    public IReadOnlySet<string> CentralPackageVersions() =>
        XDocument.Load(Path.Combine(Root, "Directory.Packages.props")).Descendants("PackageVersion")
            .Select(element => element.Attribute("Include")!.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The raw csproj attributes of every PackageReference, to find an inline version.</summary>
    public IReadOnlyList<string> InlinePackageVersions(string project) =>
        Csproj(project).Descendants("PackageReference")
            .Where(element => element.Attribute("Version") is not null)
            .Select(element => element.Attribute("Include")!.Value)
            .ToList();

    /// <summary>The properties of a csproj (the first PropertyGroup values), by name.</summary>
    public string? Property(string project, string name) =>
        Csproj(project).Descendants(name).Select(element => element.Value).FirstOrDefault();

    /// <summary>The source lines of the given projects: code, resources and Razor, without the comment lines and the build folders.</summary>
    public IEnumerable<SourceLine> SourceLines(IEnumerable<string> projects)
    {
        foreach (var project in projects)
        {
            var directory = Path.Combine(Root, project);
            var files = Directory.EnumerateFiles(directory, "*.*", SearchOption.AllDirectories)
                .Where(file => _sourceExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                .Where(file => !IsBuildOutput(file));
            foreach (var file in files)
            {
                var lines = File.ReadAllLines(file);
                for (var index = 0; index < lines.Length; index++)
                {
                    var text = lines[index];
                    if (!IsCommentLine(text))
                    {
                        yield return new SourceLine(Path.GetRelativePath(Root, file), index + 1, text);
                    }
                }
            }
        }
    }

    /// <summary>The source lines of production code (not the tests): the usings, the types and the strings the rules check.</summary>
    public IEnumerable<SourceLine> ProductionSourceLines() => SourceLines(ProductionProjects);

    /// <summary>The source lines of the production files under one folder of the AiHarness package (for example <c>Domain</c>).</summary>
    public IEnumerable<SourceLine> PackageFolderLines(string folder) =>
        ProductionSourceLines().Where(line => line.Path.Replace('\\', '/').StartsWith($"Dif.Common.AiHarness/{folder}/", StringComparison.Ordinal));

    /// <summary>Returns the file and line of each match, or nothing when the source is clean.</summary>
    public static IReadOnlyList<string> Violations(IEnumerable<SourceLine> lines, string pattern, RegexOptions options = RegexOptions.None)
    {
        var regex = new Regex(pattern, options | RegexOptions.CultureInvariant);
        return lines.Where(line => regex.IsMatch(line.Text)).Select(line => $"{line.Path}:{line.Number}: {line.Text.Trim()}").ToList();
    }

    /// <summary>The keys of a resource file (the <c>name</c> of each data element).</summary>
    public static IReadOnlySet<string> ResourceKeys(string relativePath) =>
        XDocument.Load(Path.Combine(Root, relativePath)).Descendants("data")
            .Select(element => element.Attribute("name")!.Value)
            .ToHashSet(StringComparer.Ordinal);

    private static bool IsCommentLine(string text)
    {
        var trimmed = text.TrimStart();
        return trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("/*", StringComparison.Ordinal) || trimmed.StartsWith('*');
    }

    private static bool IsBuildOutput(string file)
    {
        var parts = file.Split(Path.DirectorySeparatorChar);
        return parts.Contains("bin") || parts.Contains("obj");
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Dif.Common.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root (Dif.Common.sln) was not found from the test binaries.");
    }

    /// <summary>The markup lines of the Razor files of a project: the lines before each <c>@code</c> block (C# is not markup).</summary>
    public IEnumerable<SourceLine> RazorMarkupLines(string project)
    {
        var files = Directory.EnumerateFiles(Path.Combine(Root, project), "*.razor", SearchOption.AllDirectories).Where(file => !IsBuildOutput(file));
        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);
            for (var index = 0; index < lines.Length && !lines[index].TrimStart().StartsWith("@code", StringComparison.Ordinal); index++)
            {
                yield return new SourceLine(Path.GetRelativePath(Root, file), index + 1, lines[index]);
            }
        }
    }
}

/// <summary>One source line with its file (relative to the repository root) and line number.</summary>
public sealed record SourceLine(string Path, int Number, string Text);
