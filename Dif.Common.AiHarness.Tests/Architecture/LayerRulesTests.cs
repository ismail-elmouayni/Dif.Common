namespace Dif.Common.AiHarness.Tests.Architecture;

/// <summary>The dependency direction inside the package and at the front-end boundary: Web and Client reach the package through Client and Contracts only.</summary>
public sealed class LayerRulesTests(HarnessArchitectureFixture architecture) : IClassFixture<HarnessArchitectureFixture>
{
    private const string _outerLayers = @"^\s*using\s+Dif\.Common\.AiHarness\.(Application|Api|Hosting|Providers|Local|Mcp|Simulation)[\.;]";
    private const string _infrastructureOrApi = @"^\s*using\s+Dif\.Common\.AiHarness\.(Api|Hosting|Providers|Local|Mcp|Simulation)[\.;]";
    private const string _frontEndForbidden = @"^\s*using\s+(Dif\.Common\.AiHarness\.(Application|Domain|Api|Hosting|Providers|Local|Mcp|Simulation|Testing)|Dif\.Compta)[\.;]";

    [Fact]
    public void Domain_WhenScanned_ShouldNotUseTheOuterLayers_AC6_1()
    {
        var violations = HarnessArchitectureFixture.Violations(architecture.PackageFolderLines("Domain"), _outerLayers);

        Assert.Empty(violations);
    }

    [Fact]
    public void Application_WhenScanned_ShouldNotUseInfrastructureOrApi_AC6_1()
    {
        var violations = HarnessArchitectureFixture.Violations(architecture.PackageFolderLines("Application"), _infrastructureOrApi);

        Assert.Empty(violations);
    }

    [Fact]
    public void Contracts_WhenScanned_ShouldReferenceNoProject_AC7_5()
    {
        Assert.Empty(architecture.ProjectReferences("Dif.Common.AiHarness.Contracts"));
    }

    [Fact]
    public void Client_WhenScanned_ShouldReferenceContractsOnly_AC7_5()
    {
        Assert.Equal(["Dif.Common.AiHarness.Contracts"], architecture.ProjectReferences("Dif.Common.AiHarness.Client"));
    }

    [Fact]
    public void Web_WhenScanned_ShouldReferenceClientOnly_AC7_5()
    {
        Assert.Equal(["Dif.Common.AiHarness.Client"], architecture.ProjectReferences("Dif.Common.AiHarness.Web"));
    }

    [Fact]
    public void FrontEnds_WhenScanned_ShouldNotUseDomainApplicationOrInfrastructure_AC7_5()
    {
        var violations = HarnessArchitectureFixture.Violations(
            architecture.SourceLines(["Dif.Common.AiHarness.Client", "Dif.Common.AiHarness.Web"]),
            _frontEndForbidden);

        Assert.Empty(violations);
    }

    [Fact]
    public void Domain_WhenScanned_ShouldFindItsSources_AC6_1()
    {
        Assert.NotEmpty(architecture.PackageFolderLines("Domain"));
    }
}
