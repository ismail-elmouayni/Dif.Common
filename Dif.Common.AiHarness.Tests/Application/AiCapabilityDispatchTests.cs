using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline;
using FluentResults;

namespace Dif.Common.AiHarness.Tests.Application;

public sealed class AiCapabilityDispatchTests
{
    [Fact]
    public async Task DispatchPagedAsync_WhenHostPageShape_ShouldProjectItToTheListEnvelope()
    {
        // Arrange
        var call = AiPagingFixture.CallReturning(new HostPage<string>(["a", "b"], 5, 1, 2));

        // Act
        var result = await call.DispatchPagedAsync<ListRowsQuery, HostPage<string>, string>(
            new ListRowsQuery(),
            page => new AiPagedResponse<string>(page.Rows, page.Total, page.Number, page.Size));

        // Assert
        var envelope = Assert.IsType<JsonObject>(result.Value);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(5, envelope["total"]!.GetValue<int>()),
            () => Assert.Equal(2, envelope["returned"]!.GetValue<int>()),
            () => Assert.True(envelope["truncated"]!.GetValue<bool>()),
            () => Assert.Equal("2", envelope["nextCursor"]!.GetValue<string>()));
    }

    [Fact]
    public async Task DispatchPagedAsync_WhenHarnessPageShape_ShouldKeepTheSameEnvelope()
    {
        // Arrange
        var call = AiPagingFixture.CallReturning(new AiPagedResponse<string>(["a"], 1, 1, 10));

        // Act
        var result = await call.DispatchPagedAsync<ListRowsQuery, string>(new ListRowsQuery());

        // Assert
        var envelope = Assert.IsType<JsonObject>(result.Value);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.False(envelope["truncated"]!.GetValue<bool>()),
            () => Assert.Null(envelope["nextCursor"]));
    }

    [Fact]
    public async Task DispatchPagedAsync_WhenQueryFails_ShouldReturnTheFailureUnchanged()
    {
        // Arrange
        var call = AiPagingFixture.CallReturning(new AiPagedResponse<string>([], 0, 1, 10));
        var failing = new FailingPageMediator();
        var failingCall = call with { Mediator = failing };

        // Act
        var result = await failingCall.DispatchPagedAsync<ListRowsQuery, HostPage<string>, string>(
            new ListRowsQuery(),
            page => new AiPagedResponse<string>(page.Rows, page.Total, page.Number, page.Size));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]));
    }

    [Fact]
    public void ExternalMcp_ShouldTakeThePageSizesOfTheMcpLimits()
    {
        var profile = AiPagingProfile.ExternalMcp(AiPagingFixture.Limits(7, 40));

        Assert.Multiple(
            () => Assert.Equal(7, profile.DefaultPageSize),
            () => Assert.Equal(40, profile.MaxPageSize));
    }

    [Fact]
    public void ExternalMcp_WhenLimitsAreNull_ShouldThrow()
    {
        Assert.Throws<ArgumentNullException>(() => AiPagingProfile.ExternalMcp(null!));
    }

    [Fact]
    public void ExternalMcp_ShouldAdaptTheSchemaOfTheChatCapToTheMcpMaximum()
    {
        var adapted = AiPagingProfile.ExternalMcp(AiPagingFixture.Limits(7, 40)).AdaptSchema(AiPagingFixture.ListSchema(maximum: 25));

        Assert.Equal(40, adapted["properties"]!["pageSize"]!["maximum"]!.GetValue<int>());
    }
}

/// <summary>A mediator whose query fails with a not-found error.</summary>
public sealed class FailingPageMediator : IMediator
{
    public Task<Result<TResponse>> SendAsync<TRequest, TResponse>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IUseCase =>
        Task.FromResult(Result.Fail<TResponse>(new NotFoundError("Not found.", "Page", "none")));

    public Task<Result> SendAsync<TRequest>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IUseCase =>
        throw new NotSupportedException("The page tests dispatch queries only.");
}
