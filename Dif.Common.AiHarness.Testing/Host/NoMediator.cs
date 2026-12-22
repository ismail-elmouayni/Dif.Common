using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline;
using FluentResults;

namespace Dif.Common.AiHarness.Testing.Host;

/// <summary>A mediator that refuses every request. Used by tests whose capabilities do not dispatch through the pipeline.</summary>
public sealed class NoMediator : IMediator
{
    public Task<Result<TResponse>> SendAsync<TRequest, TResponse>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IUseCase =>
        throw new NotSupportedException("This test mediator does not dispatch requests.");

    public Task<Result> SendAsync<TRequest>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IUseCase =>
        throw new NotSupportedException("This test mediator does not dispatch requests.");
}
