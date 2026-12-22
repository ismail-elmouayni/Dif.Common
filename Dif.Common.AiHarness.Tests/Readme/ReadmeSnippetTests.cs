using System.Text.RegularExpressions;

namespace Dif.Common.AiHarness.Tests.Readme;

/// <summary>The package readme: each snippet equals its test host region, and the required sections and contracts are documented.</summary>
public sealed class ReadmeSnippetTests
{
    private static readonly string[] _requiredSnippets =
    [
        "snippet-configuration",
        "snippet-registration",
        "snippet-capability",
        "snippet-host-ports",
        "snippet-identity",
        "snippet-screens",
        "snippet-map",
    ];

    private static readonly string[] _requiredSections =
    [
        "Registration",
        "Declaring a capability",
        "Storage",
        "Host identity and tenant",
        "Protection",
        "OAuth and MCP",
        "Screens",
        "Theming",
        "Localization",
        "Prompt overrides",
        "Configuration",
        "Gotchas",
        "Upgrade notes",
    ];

    private static readonly string[] _requiredTerms =
    [
        "AddMediatorPipeline", "AddAiHarness", "MapAiHarness", "AddAiMcpAuth", "Ai:Mcp:PublicBaseUrl", "Ai:Mcp:WebBaseUrl",
        "IAiConnectionStore", "IAiConversationStore", "IAiActionStore", "IAiPolicyStore", "IAiMcpConnectionStore", "IAiAuditStore",
        "AiConnectionStoreContract", "AiMcpHostContractTests", "IAiHostContext", "IAiMembership", "IAiTenantDirectory", "IAiScreenUrls",
        "IAiSecretProtector", "IAiMcpTokenGuard", "CheckGrantAsync", "/.well-known/oauth-protected-resource", "registration_endpoint", "S256",
        "AddAiHarnessClient", "AddAiHarnessWeb", "IAiWebHost", "ProductName", "--aih-", "aih.css", "AiTexts.resx", "ServerTexts.resx",
        "ConfigureTenantEndpoints", "RequireConfirmation", "UseSimulatedProviders", "Production", "UntrustedDataSource", "ServerName",
        "TenantAccessLostAuditAction", "DefaultCulture",
    ];

    private readonly ReadmeSnippetFixture _fixture = new();

    [Theory]
    [InlineData("snippet-configuration")]
    [InlineData("snippet-registration")]
    [InlineData("snippet-capability")]
    [InlineData("snippet-host-ports")]
    [InlineData("snippet-identity")]
    [InlineData("snippet-screens")]
    [InlineData("snippet-map")]
    public void Snippet_WhenComparedWithTestHostRegion_ShouldEqualTheRegion_AC10_2(string name)
    {
        var scenario = _fixture.ReadmeSnippets();

        var readme = scenario.ReadmeSnippet(name);
        var region = scenario.TestHostRegion(name);

        Assert.Multiple(
            () => Assert.NotNull(readme),
            () => Assert.NotNull(region),
            () => Assert.Equal(region, readme));
    }

    [Fact]
    public void Snippets_WhenScanned_ShouldQuoteEveryTestHostRegion_AC10_2()
    {
        var scenario = _fixture.ReadmeSnippets();

        var missingInReadme = scenario.TestHostRegionNames().Except(scenario.SnippetNames()).ToList();
        var missingRegion = scenario.SnippetNames().Except(scenario.TestHostRegionNames()).ToList();

        Assert.Multiple(
            () => Assert.Empty(missingInReadme),
            () => Assert.Empty(missingRegion));
    }

    [Fact]
    public void Snippets_WhenScanned_ShouldIncludeTheRequiredRegions_AC10_2()
    {
        var names = _fixture.ReadmeSnippets().SnippetNames();

        Assert.Empty(_requiredSnippets.Except(names));
    }

    [Fact]
    public void Readme_WhenScanned_ShouldHaveTheRequiredSections_AC10_1()
    {
        var headings = _fixture.ReadmeSnippets().Headings();

        Assert.All(_requiredSections, section => Assert.Contains(section, headings));
    }

    [Fact]
    public void Readme_WhenScanned_ShouldNameTheRequiredContracts_AC10_1()
    {
        var text = _fixture.ReadmeSnippets().ReadmeText();

        Assert.All(_requiredTerms, term => Assert.Contains(term, text));
    }

    [Fact]
    public void Readme_WhenScanned_ShouldNotUseAccountingWords_AC1_4()
    {
        var matches = Regex.Matches(
            _fixture.ReadmeSnippets().ReadmeText(),
            @"\b(invoices?|bookkeeping|accounting|comptab\w*|facture\w*|bilan|PCG|TVA|VAT|plan comptable|journal entry|general ledger)\b",
            RegexOptions.IgnoreCase);

        Assert.Empty(matches.Select(match => match.Value));
    }
}
