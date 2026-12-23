namespace Dif.Common.Auth.Tests.Architecture;

using Fixture = AuthArchitectureFixture;

/// <summary>The packages stay reusable: no host concept, no AI harness, no database in the core package, and no copy of a shared component.</summary>
public sealed class AuthArchitectureTests(AuthArchitectureFixture architecture) : IClassFixture<AuthArchitectureFixture>
{
    private const string _anyWordPart = @"compta|accountant|accounting|invoice|facture|bilan|company|companies|invitation|\bmcp";
    private const string _wholeWords = @"\b(PCG|TVA|VAT|bookkeeping)\b";

    [Fact]
    public void ProjectReferences_WhenScanned_ShouldBeOnlyTheSharedComponents()
    {
        Assert.Multiple(
            () => Assert.Empty(architecture.ProjectReferences(Fixture.Contracts)),
            () => Assert.Equal(
                [Fixture.Contracts, "Dif.Common.Emailing", "Dif.Common.ResultExtensions", "Dif.Common.UseCaseHandling"],
                architecture.ProjectReferences(Fixture.Core)),
            () => Assert.Equal([Fixture.Core], architecture.ProjectReferences(Fixture.EntityFramework)));
    }

    [Fact]
    public void ResolvedPackages_WhenScanned_ShouldKeepEntityFrameworkOutOfTheCorePackage()
    {
        Assert.Multiple(
            () => Assert.Contains("OpenIddict.Server/", architecture.ResolvedPackages(Fixture.Core), StringComparison.Ordinal),
            () => Assert.DoesNotContain("EntityFrameworkCore", architecture.ResolvedPackages(Fixture.Core), StringComparison.OrdinalIgnoreCase),
            () => Assert.DoesNotContain("Npgsql", architecture.ResolvedPackages(Fixture.Core), StringComparison.OrdinalIgnoreCase),
            () => Assert.Empty(architecture.ResolvedPackages(Fixture.Contracts)));
    }

    [Fact]
    public void Sources_WhenScanned_ShouldNotKnowTheAiHarness()
    {
        Assert.Empty(Fixture.Matching(architecture.SourceLines(Fixture.ProductionProjects), "AiHarness"));
    }

    [Fact]
    public void AiHarness_WhenScanned_ShouldNotReferenceAuthentication()
    {
        var offenders = Directory.EnumerateDirectories(Fixture.Root, "Dif.Common.AiHarness*")
            .Select(directory => Path.GetFileName(directory)!)
            .Where(project => architecture.ProjectReferences(project).Any(reference => reference.StartsWith(Fixture.Core, StringComparison.Ordinal)));

        Assert.Empty(offenders);
    }

    [Fact]
    public void Sources_WhenScanned_ShouldCarryNoHostConcept()
    {
        var lines = architecture.SourceLines(Fixture.ProductionProjects);

        Assert.Multiple(
            () => Assert.True(lines.Count > 1000, $"Only {lines.Count} lines were scanned."),
            () => Assert.Empty(Fixture.Matching(lines, _anyWordPart)),
            () => Assert.Empty(Fixture.Matching(lines, _wholeWords)),
            () => Assert.Empty(Fixture.Matching(architecture.SourceLines([Fixture.TestHost, Fixture.Tests]).Where(line => !line.Contains("_anyWordPart", StringComparison.Ordinal)), @"Dif\.Compta")));
    }

    [Fact]
    public void Types_WhenScanned_ShouldNotRedeclareTheSharedOnes()
    {
        const string shared = @"\b(interface|class|record|struct)\s+(IMediator|ICommand|ICommandHandler|IQuery|IQueryHandler|IUnitOfWork|IPipelineBehavior|ResultError|ConflictError|NotFoundError|ValidationError)\b";

        Assert.Empty(Fixture.Matching(architecture.SourceLines(Fixture.ProductionProjects), shared));
    }

    [Fact]
    public void Projects_WhenScanned_ShouldTargetNet8WithWarningsAsErrorsAndCentralVersions()
    {
        var central = architecture.CentralPackageVersions();
        var packages = Fixture.AllProjects.SelectMany(project => architecture.Csproj(project).Descendants("PackageReference")).ToList();

        Assert.Multiple(
            () => Assert.All(Fixture.AllProjects, project => Assert.Equal("net8.0", architecture.Csproj(project).Descendants("TargetFramework").Single().Value)),
            () => Assert.All(Fixture.AllProjects, project => Assert.Equal("true", architecture.Csproj(project).Descendants("TreatWarningsAsErrors").Single().Value)),
            () => Assert.All(packages, package => Assert.Contains(package.Attribute("Include")!.Value, central)),
            () => Assert.All(packages, package => Assert.Null(package.Attribute("Version"))));
    }

    [Theory]
    [InlineData("Domain", "Application|Infrastructure|Api")]
    [InlineData("Application", "Infrastructure|Api")]
    [InlineData("Infrastructure", "Api")]
    public void Folder_WhenScanned_ShouldNotUseAnOuterLayer(string folder, string outerLayers)
    {
        var lines = architecture.SourceLines([Fixture.Core], folder);

        Assert.Multiple(
            () => Assert.NotEmpty(lines),
            () => Assert.Empty(Fixture.Matching(lines, $@"using Dif\.Common\.Auth\.({outerLayers})\b")));
    }
}
