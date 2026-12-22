using System.Text.RegularExpressions;

namespace Dif.Common.AiHarness.Tests.Architecture;

/// <summary>The package has no dependency on Compta, EF Core, OpenIddict or Identity, reuses the shared Dif.Common components and manages its versions centrally.</summary>
public sealed class PackageRulesTests(HarnessArchitectureFixture architecture) : IClassFixture<HarnessArchitectureFixture>
{
    private const string _comptaPattern = @"Dif\.Compta";
    private const string _forbiddenPackagePattern = @"^(Microsoft\.EntityFrameworkCore|OpenIddict|Microsoft\.AspNetCore\.Identity|Microsoft\.AspNetCore\.Identity\.)";

    [Fact]
    public void ProjectReferences_WhenScanned_ShouldNotIncludeAComptaProject_AC1_1()
    {
        var references = HarnessArchitectureFixture.ProductionProjects.Concat(HarnessArchitectureFixture.TestProjects)
            .SelectMany(project => architecture.ProjectReferences(project).Select(reference => $"{project} -> {reference}"))
            .Where(reference => Regex.IsMatch(reference, _comptaPattern))
            .ToList();

        Assert.Empty(references);
    }

    [Fact]
    public void Sources_WhenScanned_ShouldNotUseAComptaNamespace_AC1_1()
    {
        var violations = HarnessArchitectureFixture.Violations(
            architecture.SourceLines(HarnessArchitectureFixture.ProductionProjects.Concat(HarnessArchitectureFixture.TestProjects)),
            _comptaPattern);

        Assert.Empty(violations);
    }

    [Fact]
    public void PackageReferences_WhenScanned_ShouldNotIncludeEfCoreOpenIddictOrIdentity_AC6_1()
    {
        var packages = HarnessArchitectureFixture.ProductionProjects.Concat(HarnessArchitectureFixture.TestProjects)
            .SelectMany(project => architecture.PackageReferences(project).Select(package => $"{project} -> {package}"))
            .Where(package => Regex.IsMatch(package[(package.IndexOf("-> ", StringComparison.Ordinal) + 3)..], _forbiddenPackagePattern))
            .ToList();

        Assert.Empty(packages);
    }

    [Fact]
    public void Sources_WhenScanned_ShouldNotUseEfCoreOpenIddictOrIdentity_AC6_1()
    {
        var violations = HarnessArchitectureFixture.Violations(
            architecture.SourceLines(HarnessArchitectureFixture.ProductionProjects.Concat(HarnessArchitectureFixture.TestProjects)),
            @"^\s*using\s+(Microsoft\.EntityFrameworkCore|OpenIddict|Microsoft\.AspNetCore\.Identity)");

        Assert.Empty(violations);
    }

    [Fact]
    public void PackageReferences_WhenScanned_ShouldHaveACentralVersion_AC1_3()
    {
        var central = architecture.CentralPackageVersions();
        var missing = HarnessArchitectureFixture.ProductionProjects.Concat(HarnessArchitectureFixture.TestProjects)
            .SelectMany(project => architecture.PackageReferences(project).Select(package => $"{project} -> {package}"))
            .Where(entry => !central.Contains(entry[(entry.IndexOf("-> ", StringComparison.Ordinal) + 3)..]))
            .ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void PackageReferences_WhenScanned_ShouldNotDeclareAnInlineVersion_AC1_3()
    {
        var inline = HarnessArchitectureFixture.ProductionProjects.Concat(HarnessArchitectureFixture.TestProjects)
            .SelectMany(project => architecture.InlinePackageVersions(project).Select(package => $"{project} -> {package}"))
            .ToList();

        Assert.Empty(inline);
    }

    [Fact]
    public void ProjectReferences_WhenScanned_ShouldReuseUseCaseHandlingAndResultExtensions_AC1_2()
    {
        var references = architecture.ProjectReferences("Dif.Common.AiHarness");

        Assert.Multiple(
            () => Assert.Contains("Dif.Common.UseCaseHandling", references),
            () => Assert.Contains("Dif.Common.ResultExtensions", references));
    }

    [Fact]
    public void Types_WhenScanned_ShouldNotRedeclareUseCaseHandlingOrResultTypes_AC1_2()
    {
        const string shared = @"\b(interface|class|record|struct)\s+(IMediator|ICommand|ICommandHandler|IQuery|IQueryHandler|IUnitOfWork|IAtomicTransaction|IPipelineBehavior|ResultError|ConflictError|NotFoundError|ValidationError)\b";

        var violations = HarnessArchitectureFixture.Violations(architecture.ProductionSourceLines(), shared);

        Assert.Empty(violations);
    }

    [Fact]
    public void Projects_WhenScanned_ShouldTargetNet8AndTreatWarningsAsErrors_AC1()
    {
        var offenders = HarnessArchitectureFixture.ProductionProjects
            .Where(project => architecture.Property(project, "TargetFramework") != "net8.0"
                || architecture.Property(project, "TreatWarningsAsErrors") != "true")
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void SourceLines_WhenScanned_ShouldFindTheProductionSources_AC1_1()
    {
        var count = architecture.ProductionSourceLines().Count();

        Assert.True(count > 1000, $"Only {count} production lines were scanned: the architecture rules would pass on nothing.");
    }
}
