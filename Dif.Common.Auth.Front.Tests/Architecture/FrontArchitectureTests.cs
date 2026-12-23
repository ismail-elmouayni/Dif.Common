namespace Dif.Common.Auth.Front.Tests.Architecture;

using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Front.Tests.Support;

/// <summary>The client package runs without ASP.NET Core, the web package without the server, and neither knows a host or the AI harness.</summary>
public sealed class FrontArchitectureTests
{
    public static readonly TheoryData<string> Packages = [PackageSources.Client, PackageSources.Web];

    [Fact]
    public void References_WhenScanned_ShouldBeOnlyTheDesignedOnes()
    {
        Assert.Multiple(
            () => Assert.Equal([PackageSources.Contracts], PackageSources.References(PackageSources.Client, "ProjectReference")),
            () => Assert.Equal(["Microsoft.Extensions.Http"], PackageSources.References(PackageSources.Client, "PackageReference")),
            () => Assert.Empty(PackageSources.References(PackageSources.Client, "FrameworkReference")),
            () => Assert.Equal([PackageSources.Client], PackageSources.References(PackageSources.Web, "ProjectReference")),
            () => Assert.Equal(["Microsoft.AspNetCore.Authentication.OpenIdConnect"], PackageSources.References(PackageSources.Web, "PackageReference")),
            () => Assert.DoesNotContain(PackageSources.Web, PackageSources.References(PackageSources.Core, "ProjectReference")));
    }

    [Fact]
    public void Client_WhenBuilt_ShouldNotDependOnAspNetCore()
    {
        Assert.Multiple(
            () => Assert.DoesNotContain(PackageSources.ResolvedLibraries(PackageSources.Client), library => library.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)),
            () => Assert.DoesNotContain(typeof(AuthClient).Assembly.GetReferencedAssemblies(), assembly => assembly.Name!.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)));
    }

    [Fact]
    public void Web_WhenBuilt_ShouldNotContainTheServer()
    {
        Assert.DoesNotContain(PackageSources.ResolvedLibraries(PackageSources.Web), library => library == PackageSources.Core || library.StartsWith("OpenIddict", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public void Sources_WhenScanned_ShouldCarryNoHostConcept(string project)
    {
        Assert.Multiple(
            () => Assert.NotEmpty(PackageSources.Sources(project)),
            () => Assert.Empty(PackageSources.Matching(project, "compta|accountant|accounting|invoice|facture|bilan|company|companies|invitation")));
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public void Project_WhenRead_ShouldNotReferenceTheAiHarnessAndShouldTreatWarningsAsErrors(string project)
    {
        Assert.Multiple(
            () => Assert.DoesNotContain(PackageSources.ResolvedLibraries(project), library => library.Contains("AiHarness", StringComparison.Ordinal)),
            () => Assert.Equal("true", PackageSources.Csproj(project).Descendants("TreatWarningsAsErrors").Single().Value),
            () => Assert.All(PackageSources.Csproj(project).Descendants("PackageReference"), package => Assert.Null(package.Attribute("Version"))));
    }

    [Fact]
    public void PasswordField_WhenEmbeddedInTheServer_ShouldBeTheFilesOfTheWebPackage()
    {
        var core = typeof(Dif.Common.Auth.Api.SignInPage).Assembly;

        Assert.Multiple(
            () => Assert.Equal(PackageSources.Read(PackageSources.Web, "Components", "PasswordField.razor.css"), Embedded(core, "password-field.css")),
            () => Assert.Equal(PackageSources.Read(PackageSources.Web, "wwwroot", "password-visibility.js"), Embedded(core, "password-visibility.js")),
            () => Assert.Empty(Directory.EnumerateFiles(Path.Combine(PackageSources.Root, PackageSources.Core), "password-*", SearchOption.AllDirectories)));
    }

    private static string Embedded(System.Reflection.Assembly assembly, string name)
    {
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
