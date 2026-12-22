using Dif.Common.AiHarness.Testing.Contracts;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>Runs the host-independent MCP contract against the TestHost.</summary>
public sealed class TestHostMcpContractTests : AiMcpHostContractTests, IClassFixture<AiTestHostFixture>
{
    private readonly AiTestHostFixture _fixture;

    public TestHostMcpContractTests(AiTestHostFixture fixture) => _fixture = fixture;

    protected override HttpClient CreateAnonymousClient() => _fixture.CreateClient();

    protected override string McpResource => AiTestHostFixture.McpAudience;
}
