using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Testing.Host;
using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.Tests.Hosting;

/// <summary>A host port wins over the package default whether it is registered before or after <c>AddAiHarness</c>.</summary>
public sealed class AiHarnessPortOrderTests
{
    [Fact]
    public void HostMembership_WhenRegisteredBeforeAddAiHarness_ShouldBeResolved()
    {
        var membership = new AiHarnessHostFixture()
            .WithServiceBefore(services => services.AddScoped<IAiMembership, FakeAiMembership>())
            .Register()
            .Resolve<IAiMembership>();

        Assert.IsType<FakeAiMembership>(membership);
    }

    [Fact]
    public void HostMembership_WhenRegisteredAfterAddAiHarness_ShouldBeResolved()
    {
        var membership = new AiHarnessHostFixture()
            .WithServiceAfter(services => services.AddScoped<IAiMembership, FakeAiMembership>())
            .Register()
            .Resolve<IAiMembership>();

        Assert.IsType<FakeAiMembership>(membership);
    }

    [Fact]
    public void HostTokenGuard_WhenRegisteredBeforeAddAiHarness_ShouldBeResolved()
    {
        var guard = new AiHarnessHostFixture()
            .WithServiceBefore(services => services.AddScoped<IAiMcpTokenGuard, AlwaysGrantedTokenGuard>())
            .Register()
            .Resolve<IAiMcpTokenGuard>();

        Assert.IsType<AlwaysGrantedTokenGuard>(guard);
    }

    [Fact]
    public void HostTokenGuard_WhenRegisteredAfterAddAiHarness_ShouldBeResolved()
    {
        var guard = new AiHarnessHostFixture()
            .WithServiceAfter(services => services.AddScoped<IAiMcpTokenGuard, AlwaysGrantedTokenGuard>())
            .Register()
            .Resolve<IAiMcpTokenGuard>();

        Assert.IsType<AlwaysGrantedTokenGuard>(guard);
    }

    private sealed class AlwaysGrantedTokenGuard : IAiMcpTokenGuard
    {
        public Task<bool> CheckGrantAsync(Guid connectionId, string identitySubject, CancellationToken cancellationToken) => Task.FromResult(true);
    }
}
