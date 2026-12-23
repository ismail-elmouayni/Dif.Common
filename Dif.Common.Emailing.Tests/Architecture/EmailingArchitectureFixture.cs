namespace Dif.Common.Emailing.Tests.Architecture;

using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

/// <summary>Reads the emailing projects of the repository (project files, resolved packages, source lines) for the architecture tests.</summary>
public sealed class EmailingArchitectureFixture
{
    public const string Emailing = "Dif.Common.Emailing";
    public const string EntityFramework = "Dif.Common.Emailing.EntityFrameworkCore";
    public const string Tests = "Dif.Common.Emailing.Tests";

    public static readonly string[] ProductionProjects = [Emailing, EntityFramework];
    public static readonly string[] AllProjects = [Emailing, EntityFramework, Tests];

    public static readonly string Root = FindRoot();

    public XDocument Csproj(string project) => XDocument.Load(Path.Combine(Root, project, project + ".csproj"));

    public IReadOnlyList<string> ProjectReferences(string project) =>
        Csproj(project).Descendants("ProjectReference")
            .Select(element => Path.GetFileNameWithoutExtension(element.Attribute("Include")!.Value.Replace('\\', '/')))
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>Every package of the restored graph, transitive ones included.</summary>
    public string ResolvedPackages(string project)
    {
        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, project, "obj", "project.assets.json")));
        return string.Join('\n', assets.RootElement.GetProperty("libraries").EnumerateObject().Select(library => library.Name));
    }

    public IReadOnlySet<string> CentralPackageVersions() =>
        XDocument.Load(Path.Combine(Root, "Directory.Packages.props")).Descendants("PackageVersion")
            .Select(element => element.Attribute("Include")!.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Lines of code of the projects, without comments and build output.</summary>
    public IReadOnlyList<string> SourceLines(IEnumerable<string> projects, string folder = "") =>
        projects.SelectMany(project => Directory.EnumerateFiles(Path.Combine(Root, project, folder), "*.cs", SearchOption.AllDirectories))
            .Where(file => !Path.GetRelativePath(Root, file).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(file => File.ReadAllLines(file).Select((line, index) => (Line: line, Location: $"{Path.GetRelativePath(Root, file)}:{index + 1}")))
            .Where(entry => !entry.Line.TrimStart().StartsWith("//", StringComparison.Ordinal))
            .Select(entry => $"{entry.Location}: {entry.Line.Trim()}")
            .ToList();

    public static IReadOnlyList<string> Matching(IEnumerable<string> lines, string pattern) =>
        lines.Where(line => Regex.IsMatch(line, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).ToList();

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Dif.Common.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root (Dif.Common.sln) was not found from the test binaries.");
    }
}
