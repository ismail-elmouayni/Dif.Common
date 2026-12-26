using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// One invocation of a capability. <see cref="TenantId"/> comes from the established tenant, never from the model. <see cref="AttestAccuracy"/>
/// is the human attestation of a transmission and is only ever set from the human decision. <see cref="Since"/> is the confirmation instant,
/// used by verifications; <see cref="Now"/> is the instant of the check, used for grace periods.
/// </summary>
public sealed record AiCapabilityCall(
    Guid TenantId,
    JsonNode Arguments,
    IMediator Mediator,
    bool AttestAccuracy,
    DateTimeOffset? Since,
    DateTimeOffset Now,
    CancellationToken CancellationToken,
    AiPagingProfile? Paging = null)
{
    public AiArguments Args => new(Arguments);

    /// <summary>The web search of the turn; null outside a chat turn whose provider can search.</summary>
    public AiTurnWebSearch? WebSearch { get; init; }

    /// <summary>
    /// Dispatches the wrapped request through the mediator, so every existing rule, validator, transaction and access check applies. A failure is
    /// returned as is; no business rule is repeated here.
    /// </summary>
    public async Task<Result<object>> DispatchAsync<TRequest, TResponse>(TRequest request)
        where TRequest : IUseCase
    {
        var result = await Mediator.SendAsync<TRequest, TResponse>(request, CancellationToken);
        return result.IsFailed
            ? Result.Fail<object>(result.Errors)
            : Result.Ok<object>(result.Value!);
    }

    /// <summary>Dispatches a paged list query and returns it with the list envelope.</summary>
    public Task<Result<object>> DispatchPagedAsync<TRequest, TItem>(TRequest request)
        where TRequest : IUseCase =>
        DispatchPagedAsync<TRequest, AiPagedResponse<TItem>, TItem>(request, page => page);

    /// <summary>
    /// Dispatches a paged list query whose response is any page shape (a host's own paged record): <paramref name="toPage"/> projects it onto the
    /// harness page, so the handler keeps its response type and the envelope stays the same for every list tool.
    /// </summary>
    public async Task<Result<object>> DispatchPagedAsync<TRequest, TPage, TItem>(TRequest request, Func<TPage, AiPagedResponse<TItem>> toPage)
        where TRequest : IUseCase
    {
        ArgumentNullException.ThrowIfNull(toPage);
        var result = await Mediator.SendAsync<TRequest, TPage>(request, CancellationToken);
        return result.IsFailed
            ? Result.Fail<object>(result.Errors)
            : Result.Ok<object>(AiResultShaping.ForPaged(toPage(result.Value)));
    }

    /// <summary>Dispatches a query that returns a whole list, with the same envelope so every list tool has the same fields.</summary>
    public async Task<Result<object>> DispatchListAsync<TRequest, TItem>(TRequest request)
        where TRequest : IUseCase
    {
        var result = await Mediator.SendAsync<TRequest, IReadOnlyList<TItem>>(request, CancellationToken);
        return result.IsFailed
            ? Result.Fail<object>(result.Errors)
            : Result.Ok<object>(AiResultShaping.ForList(result.Value));
    }
}
