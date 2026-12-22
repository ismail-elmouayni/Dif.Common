using System.Net;
using Dif.Common.AiHarness.TestHost;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>The RCL screens are mounted by the test host through its wrapper pages and render their markup.</summary>
public sealed class ScreensRenderTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task ConnectionsPage_WhenRequested_ShouldRenderTheConnectionsView_AC7_1()
    {
        var response = await fixture.CreateClient().GetAsync("/screens/connections");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Multiple(
            () => Assert.True(response.IsSuccessStatusCode, body),
            () => Assert.Contains("aih-", body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task PolicyPage_WhenRequestedForATenant_ShouldRenderThePolicyView_AC7_1()
    {
        var response = await fixture.CreateClient().GetAsync($"/screens/tenants/{Guid.NewGuid():D}/policy");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Multiple(
            () => Assert.True(response.IsSuccessStatusCode, body),
            () => Assert.Contains("aih-", body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ConfirmationPage_WhenRequestedForAnAction_ShouldRenderTheConfirmView_AC7_1()
    {
        var response = await fixture.CreateClient().GetAsync($"/screens/tenants/{Guid.NewGuid():D}/actions/{Guid.NewGuid():D}/confirm");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Multiple(
            () => Assert.True(response.IsSuccessStatusCode, body),
            () => Assert.Contains("aih-", body, StringComparison.Ordinal));
    }
}
