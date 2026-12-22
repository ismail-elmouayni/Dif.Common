using Dif.Common.AiHarness.Application.Options;
using Microsoft.Extensions.Options;

namespace Dif.Common.AiHarness.Tests.Hosting;

/// <summary>The sources of the options: the <c>Ai:*</c> configuration binds first, then the code options of <c>AddAiHarness</c> apply on top.</summary>
public sealed class AiHarnessOptionsPrecedenceTests
{
    [Fact]
    public void McpCodeOptions_WhenConfigurationSectionExists_ShouldWinForTheKeysSetInCode()
    {
        var mcp = new AiHarnessHostFixture()
            .WithSetting("Ai:Mcp:ServerName", "from-config")
            .WithSetting("Ai:Mcp:TenantAccessLostAuditAction", "ai.from_config")
            .WithSetting("Ai:Mcp:PublicBaseUrl", "https://config.example")
            .WithOptions(options => options.Mcp.ServerName = "from-code")
            .Register()
            .Resolve<AiMcpOptions>();

        Assert.Multiple(
            () => Assert.Equal("from-code", mcp.ServerName),
            () => Assert.Equal("ai.from_config", mcp.TenantAccessLostAuditAction),
            () => Assert.Equal("https://config.example", mcp.PublicBaseUrl));
    }

    [Fact]
    public void McpOptions_WhenNeitherConfigurationNorCodeSetsAKey_ShouldKeepThePackageDefault()
    {
        var mcp = new AiHarnessHostFixture().Register().Resolve<AiMcpOptions>();

        Assert.Equal("ai-harness", mcp.ServerName);
    }

    [Fact]
    public void LimitsCodeOptions_WhenConfigurationSetsTheSameSection_ShouldWinOnlyForTheKeysSetInCode()
    {
        var limits = new AiHarnessHostFixture()
            .WithSetting("Ai:Limits:MaxToolCallsPerTurn", "3")
            .WithSetting("Ai:Limits:TurnTimeoutSeconds", "120")
            .WithOptions(options => options.Limits.MaxToolCallsPerTurn = 5)
            .Register()
            .Resolve<AiLimitsOptions>();

        Assert.Multiple(
            () => Assert.Equal(5, limits.MaxToolCallsPerTurn),
            () => Assert.Equal(120, limits.TurnTimeoutSeconds));
    }

    [Fact]
    public void ProviderEndpointsCodeOptions_WhenConfigurationSetsAnotherProvider_ShouldKeepBothSources()
    {
        var providers = new AiHarnessHostFixture()
            .WithSetting("Ai:Providers:Anthropic:BaseUrl", "https://config.example/anthropic")
            .WithOptions(options => options.ProviderEndpoints.OpenAi.BaseUrl = "https://code.example/openai")
            .Register()
            .Resolve<IOptions<AiProvidersOptions>>()
            .Value;

        Assert.Multiple(
            () => Assert.Equal("https://config.example/anthropic", providers.Anthropic.BaseUrl),
            () => Assert.Equal("https://code.example/openai", providers.OpenAi.BaseUrl));
    }

    [Fact]
    public void ModelCatalog_WhenConfigurationAndCodeAddEntries_ShouldKeepConfigurationFirstAndCodeAfter()
    {
        var models = new AiHarnessHostFixture()
            .WithSetting("Ai:Models:0:Provider", "anthropic")
            .WithSetting("Ai:Models:0:ModelId", "config-model")
            .WithOptions(options => options.Models.Models.Add(new AiCatalogEntry { Provider = "openai", ModelId = "code-model" }))
            .Register()
            .Resolve<AiModelCatalogOptions>();

        Assert.Equal(["config-model", "code-model"], models.Models.Select(entry => entry.ModelId));
    }
}
