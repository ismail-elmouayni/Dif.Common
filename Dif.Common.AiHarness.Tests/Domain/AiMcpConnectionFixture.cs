using Dif.Common.AiHarness.Domain.Mcp;

namespace Dif.Common.AiHarness.Tests.Domain;

public sealed class AiMcpConnectionFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public AiMcpConnectionScenario Connection() => new();
}

public sealed class AiMcpConnectionScenario
{
    private IEnumerable<string> _scopes = [AiMcpScopes.Read, AiMcpScopes.Write];

    public AiMcpConnectionScenario WithScopes(params string[] scopes)
    {
        _scopes = scopes;
        return this;
    }

    public FluentResults.Result<AiMcpConnection> Grant() => AiMcpConnection.Grant(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        "client-1",
        "Some assistant",
        _scopes,
        "authorization-1",
        AiMcpConnectionFixture.Now);

    public AiMcpConnection Build() => Grant().Value;
}
