namespace Dif.Common.Auth.Front.Tests.Support;

using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

/// <summary>Reads the client and web packages in the repository: project files, resolved packages, sources and stylesheets.</summary>
internal static class PackageSources
{
    public const string Contracts = "Dif.Common.Auth.Contracts";
    public const string Core = "Dif.Common.Auth";
    public const string Client = "Dif.Common.Auth.Client";
    public const string Web = "Dif.Common.Auth.Web";
    public const string TestHost = "Dif.Common.Auth.TestHost";
    public const string Tests = "Dif.Common.Auth.Front.Tests";

    public static readonly string Root = FindRoot();

    public static string Read(params string[] path) => File.ReadAllText(Path.Combine([Root, .. path])).ReplaceLineEndings("\n");

    public static XDocument Csproj(string project) => XDocument.Load(Path.Combine(Root, project, project + ".csproj"));

    public static IReadOnlyList<string> References(string project, string kind) => Csproj(project).Descendants(kind)
        .Select(element => element.Attribute("Include")!.Value.Replace('\\', '/'))
        .Select(include => kind == "ProjectReference" ? Path.GetFileNameWithoutExtension(include) : include)
        .Order(StringComparer.Ordinal)
        .ToList();

    /// <summary>Every package and project of the restored graph, transitive ones included.</summary>
    public static IReadOnlyList<string> ResolvedLibraries(string project)
    {
        using var assets = JsonDocument.Parse(Read(project, "obj", "project.assets.json"));
        return assets.RootElement.GetProperty("libraries").EnumerateObject().Select(library => library.Name.Split('/')[0]).ToList();
    }

    /// <summary>The code of a package, one entry per file: C#, Razor, styles, scripts and resources, without build output.</summary>
    public static IReadOnlyList<(string File, string Text)> Sources(string project) =>
        Directory.EnumerateFiles(Path.Combine(Root, project), "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".razor" or ".css" or ".js" or ".resx" or ".csproj" or ".md")
            .Select(file => Path.GetRelativePath(Root, file))
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Select(file => (file, Read(file)))
            .ToList();

    /// <summary>The files whose text matches a pattern, with the match.</summary>
    public static IReadOnlyList<string> Matching(string project, string pattern) => Sources(project)
        .SelectMany(source => Regex.Matches(source.Text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Select(match => $"{source.File}: {match.Value}"))
        .ToList();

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
