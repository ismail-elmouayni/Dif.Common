namespace Dif.Common.Emailing.Tests.Infrastructure;

/// <summary>A private scratch folder per test, removed on dispose, so catalog files never leak between tests.</summary>
public sealed class EmailingTestDirectory : IDisposable
{
    public EmailingTestDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dif-emailing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name = "email-templates.json") => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            foreach (var entry in Directory.GetFiles(Path))
            {
                System.IO.File.SetAttributes(entry, FileAttributes.Normal);
            }

            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // A locked scratch file is left for the OS temp cleanup; it cannot affect other tests.
        }
    }
}
