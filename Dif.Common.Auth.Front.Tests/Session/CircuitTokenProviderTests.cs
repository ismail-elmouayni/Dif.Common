namespace Dif.Common.Auth.Front.Tests.Session;

public sealed class CircuitTokenProviderTests
{
    [Fact]
    public async Task GetAsync_WhenCalledInAuthenticatedRequest_ShouldUseRequestPrincipal()
    {
        var provider = CircuitTokenProviderFixture.ForRequest(authenticated: true);

        var tokens = await provider.GetAsync();

        Assert.Equal(CircuitTokenProviderFixture.Tokens, tokens);
    }

    [Fact]
    public async Task GetAsync_WhenCalledInAnonymousRequest_ShouldReturnNoTokens()
    {
        var provider = CircuitTokenProviderFixture.ForRequest(authenticated: false);

        var tokens = await provider.GetAsync();

        Assert.Null(tokens);
    }

    [Fact]
    public async Task GetAsync_WhenCalledInCircuit_ShouldUseAuthenticationState()
    {
        var provider = CircuitTokenProviderFixture.ForCircuit();

        var tokens = await provider.GetAsync();

        Assert.Equal(CircuitTokenProviderFixture.Tokens, tokens);
    }
}
