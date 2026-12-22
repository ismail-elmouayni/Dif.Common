using Microsoft.AspNetCore.Routing;

namespace Dif.Common.AiHarness.Tests.Hosting;

/// <summary>The host adds conventions to one tenant operation by its endpoint name, and the other operations are left as they are.</summary>
public sealed class AiHarnessOperationConventionTests
{
    private sealed record OperationMarker;

    [Fact]
    public void ConfigureOperation_WhenRegisteredForOneOperation_ShouldApplyOnlyToThatEndpoint()
    {
        var endpoints = new AiHarnessEndpointFixture()
            .WithOperationMarker("GetAiPolicy", new OperationMarker())
            .MapEndpoints();

        var policy = endpoints.Single(endpoint => NameOf(endpoint) == "GetAiPolicy");
        var status = endpoints.Single(endpoint => NameOf(endpoint) == "GetAiCompanyStatus");

        Assert.Multiple(
            () => Assert.Single(policy.Metadata.OfType<OperationMarker>()),
            () => Assert.Empty(status.Metadata.OfType<OperationMarker>()));
    }

    [Fact]
    public void ConfigureOperation_WhenRegisteredTwiceForTheSameOperation_ShouldApplyBothConventions()
    {
        var endpoints = new AiHarnessEndpointFixture()
            .WithOperationMarker("SendAiMessage", new OperationMarker())
            .WithOperationMarker("SendAiMessage", new OperationMarker())
            .MapEndpoints();

        var send = endpoints.Single(endpoint => NameOf(endpoint) == "SendAiMessage");

        Assert.Equal(2, send.Metadata.OfType<OperationMarker>().Count());
    }

    private static string? NameOf(RouteEndpoint endpoint) => endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName;
}
