namespace Dif.Common.AiHarness.Front.Tests.Session;

/// <summary>The panel state: open and close, the tenant generation, and the pending-confirmation count.</summary>
public sealed class AiChatSessionTests
{
    private static readonly Guid _tenantA = new("6f0c3e52-2a7d-4f5b-9c1e-3b8a7d2e1f40");

    private static readonly Guid _tenantB = new("6f0c3e52-2a7d-4f5b-9c1e-3b8a7d2e1f41");

    private readonly AiChatSessionFixture _fixture = new();

    [Fact]
    public void Toggle_WhenCalledTwice_ShouldReturnToClosedAndNotifyEachChange()
    {
        var scenario = _fixture.CreateSession().Observe().ToggleTwice();

        Assert.Multiple(
            () => Assert.False(scenario.Session.IsOpen),
            () => Assert.Equal(2, scenario.Changes));
    }

    [Fact]
    public void Close_WhenAlreadyClosed_ShouldNotNotify()
    {
        var scenario = _fixture.CreateSession().Observe();

        scenario.Session.Close();

        Assert.Equal(0, scenario.Changes);
    }

    [Fact]
    public void SetTenant_WhenTenantChanges_ShouldStartANewGeneration()
    {
        var scenario = _fixture.CreateSession().WithTenant(_tenantA).Observe().SetTenant(_tenantB);

        Assert.Multiple(
            () => Assert.Equal(_tenantB, scenario.Session.TenantId),
            () => Assert.Equal(2, scenario.Session.Generation),
            () => Assert.Equal(1, scenario.Changes));
    }

    [Fact]
    public void SetTenant_WhenTenantIsTheSame_ShouldKeepTheGeneration()
    {
        var scenario = _fixture.CreateSession().WithTenant(_tenantA).Observe().SetTenant(_tenantA);

        Assert.Multiple(
            () => Assert.Equal(1, scenario.Session.Generation),
            () => Assert.Equal(0, scenario.Changes));
    }

    [Fact]
    public void SetPendingCount_WhenNegative_ShouldClampToZero()
    {
        var scenario = _fixture.CreateSession().SetPendingCount(-3);

        Assert.Equal(0, scenario.Session.PendingCount);
    }

    [Fact]
    public void SetPendingCount_WhenValueIsSet_ShouldNotifyOnlyOnChange()
    {
        var scenario = _fixture.CreateSession().Observe().SetPendingCount(2).SetPendingCount(2);

        Assert.Multiple(
            () => Assert.Equal(2, scenario.Session.PendingCount),
            () => Assert.Equal(1, scenario.Changes));
    }

    [Fact]
    public void Open_WhenPanelWasClosed_ShouldBeOpen()
    {
        var scenario = _fixture.CreateSession().WithOpenPanel();

        Assert.True(scenario.Session.IsOpen);
    }
}
