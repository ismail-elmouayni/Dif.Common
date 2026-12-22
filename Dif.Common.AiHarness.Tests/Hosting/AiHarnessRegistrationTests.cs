namespace Dif.Common.AiHarness.Tests.Hosting;

/// <summary>The registration of the harness: the startup check reports the host ports it needs, and the simulated provider is refused in Production.</summary>
public sealed class AiHarnessRegistrationTests
{
    [Fact]
    public async Task StartupCheckReportsTheHostPortsThatAreNotRegistered()
    {
        var failure = await new AiHarnessHostFixture().Register().RunStartupCheckAsync();

        Assert.Multiple(
            () => Assert.Contains("IAiHostContext", failure, StringComparison.Ordinal),
            () => Assert.Contains("IAiConnectionStore", failure, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SimulatedProviderIsRefusedInProduction()
    {
        var failure = await new AiHarnessHostFixture()
            .WithSetting("Ai:Provider:UseFake", "true")
            .WithHostEnvironment("Production")
            .Register()
            .RunStartupCheckAsync();

        Assert.Contains("refused in Production", failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SimulatedProviderIsAllowedOutsideProduction()
    {
        var failure = await new AiHarnessHostFixture()
            .WithSetting("Ai:Provider:UseFake", "true")
            .WithHostEnvironment("Development")
            .Register()
            .RunStartupCheckAsync();

        Assert.DoesNotContain("refused in Production", failure, StringComparison.Ordinal);
    }
}
