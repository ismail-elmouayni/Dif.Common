using System.Net;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>
/// The package enforces the membership of every tenant route: a caller who is not an active member of the tenant is refused with 403 before the handler
/// runs, so the answer never depends on whether the conversation, the action or the tenant data exists.
/// </summary>
public sealed class TenantMembershipEndpointTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task StartConversation_WhenNotMember_ShouldRefuseAsForbidden()
    {
        var scenario = fixture.Scenario().WithoutMembership().Arrange();

        var response = await scenario.StartConversationAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SendMessage_WhenNotMemberAndConversationUnknown_ShouldRefuseAsForbiddenNotNotFound()
    {
        var scenario = fixture.Scenario().WithoutMembership().Arrange();

        var response = await scenario.SendMessageAsync(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PendingActions_WhenNotMember_ShouldRefuseAsForbidden()
    {
        var scenario = fixture.Scenario().WithoutMembership().Arrange();

        var response = await scenario.PendingActionsAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DecideAction_WhenNotMemberAndActionUnknown_ShouldRefuseAsForbiddenNotNotFound()
    {
        var scenario = fixture.Scenario().WithoutMembership().Arrange();

        var response = await scenario.DecideActionAsync(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Status_WhenNotMember_ShouldRefuseAsForbidden()
    {
        var scenario = fixture.Scenario().WithoutMembership().Arrange();

        var response = await scenario.StatusAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Status_WhenMember_ShouldReturnOk()
    {
        var scenario = fixture.Scenario().Arrange();

        var response = await scenario.StatusAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
