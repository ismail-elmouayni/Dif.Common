using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline;
using FluentResults;

namespace Dif.Common.AiHarness.Tests.Application;

/// <summary>Owns the page-size and page-dispatch scenarios of the external channel: the schema and the description adapt to the profile.</summary>
public sealed class AiPagingFixture
{
    public static AiPagingProfile External() => new(10, 30);

    public static McpLimitsOptions Limits(int pageSize, int maxPageSize) => new() { ToolPageSize = pageSize, ToolMaxPageSize = maxPageSize };

    public static JsonObject ListSchema(int maximum) => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["pageSize"] = new JsonObject { ["type"] = "integer", ["maximum"] = maximum, ["description"] = "Lines per page, 10 au plus." },
        },
    };

    /// <summary>A capability call whose mediator answers every query with the given page.</summary>
    public static AiCapabilityCall CallReturning(object page) =>
        new(Guid.NewGuid(), new JsonObject(), new ScriptedPageMediator(page), AttestAccuracy: false, Since: null, Now: DateTimeOffset.UtcNow, CancellationToken.None);
}

/// <summary>A host paged response with its own member names, not the harness page: the dispatch must project it.</summary>
public sealed record HostPage<T>(IReadOnlyList<T> Rows, int Total, int Number, int Size);

/// <summary>A paged query of the tests; the mediator answers it with the scripted page.</summary>
public sealed record ListRowsQuery : IUseCase;

/// <summary>Answers every query with one scripted response, whatever its response type.</summary>
public sealed class ScriptedPageMediator(object response) : IMediator
{
    public Task<Result<TResponse>> SendAsync<TRequest, TResponse>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IUseCase =>
        Task.FromResult(Result.Ok((TResponse)response));

    public Task<Result> SendAsync<TRequest>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IUseCase =>
        throw new NotSupportedException("The page tests dispatch queries only.");
}
