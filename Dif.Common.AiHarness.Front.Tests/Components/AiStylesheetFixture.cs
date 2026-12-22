namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>Reads the package stylesheet of the Razor library (<c>aih.css</c>) from the repository, for the theme and focus tests.</summary>
public sealed class AiStylesheetFixture
{
    private static readonly string _path = Path.Combine(FindRoot(), "Dif.Common.AiHarness.Web", "wwwroot", "aih.css");

    public string Css { get; } = File.ReadAllText(_path);

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Dif.Common.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root (Dif.Common.sln) was not found.");
    }
}
