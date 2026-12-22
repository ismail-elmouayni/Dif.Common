using System.Globalization;
using Dif.Common.AiHarness.Application.Actions;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.UseCaseHandling.AspNet;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline;
using FluentResults;
using Microsoft.AspNetCore.Http;

namespace Dif.Common.AiHarness.Api;

/// <summary>The shared helpers of the harness endpoints: the tenant route, the tenant read from the route, and the result mapping.</summary>
internal static class AiEndpointSupport
{
    private const string _errorTypeKey = "ErrorType";
    private const string _forbiddenErrorType = "Forbidden";

    /// <summary>The template of a tenant route, for example <c>/companies/{companyId:guid}/ai</c>, with the host's segment and parameter names.</summary>
    public static string TenantPrefix(AiRouteOptions routes) => $"/{routes.TenantSegment}/{{{routes.TenantParameter}:guid}}/ai";

    /// <summary>The tenant identifier of the route. The router guarantees a GUID (the route constraint).</summary>
    public static Guid TenantOf(HttpContext http, AiRouteOptions routes) =>
        Guid.Parse(http.Request.RouteValues[routes.TenantParameter]?.ToString() ?? throw new InvalidOperationException("The tenant route value is missing."));

    /// <summary>Sends the use case through the mediator and maps its result to the HTTP answer.</summary>
    public static async Task<IResult> SendAsync<TRequest, TResponse>(IMediator mediator, TRequest request, CancellationToken cancellationToken)
        where TRequest : IUseCase
    {
        var result = await mediator.SendAsync<TRequest, TResponse>(request, cancellationToken);
        return result.ToAiResult();
    }

    /// <summary>Sends a command without a response through the mediator and maps its result to the HTTP answer.</summary>
    public static async Task<IResult> SendAsync<TRequest>(IMediator mediator, TRequest request, CancellationToken cancellationToken)
        where TRequest : IUseCase
    {
        var result = await mediator.SendAsync<TRequest>(request, cancellationToken);
        return result.ToAiResult();
    }

    /// <summary>Sends a command that is accepted for later work: a success is 202 Accepted, a failure maps like the other endpoints.</summary>
    public static async Task<IResult> AcceptedAsync<TRequest>(IMediator mediator, TRequest request, CancellationToken cancellationToken)
        where TRequest : IUseCase
    {
        var result = await mediator.SendAsync<TRequest>(request, cancellationToken);
        return result.IsSuccess ? Results.Accepted() : result.ToAiResult();
    }

    /// <summary>The 400 answer of an unknown route or body value: the name is in the problem, never a silent default.</summary>
    public static IResult InvalidValue(string name, string value) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [name] = [string.Format(CultureInfo.InvariantCulture, AiServerTexts.Get("Api.UnknownValue"), value)] }, statusCode: StatusCodes.Status400BadRequest);

    /// <summary>
    /// A failure of kind <c>Forbidden</c> is a 403 and a temporary failure (<c>AiUnavailable</c>) a retryable 503; every other failure keeps the mapping
    /// of <c>UseCaseHandling</c>.
    /// </summary>
    public static IResult ToAiResult<T>(this Result<T> result) =>
        ToAiFailure(result) ?? result.ToHttpResult();

    public static IResult ToAiResult(this Result result) =>
        ToAiFailure(result) ?? result.ToHttpResult();

    private static IResult? ToAiFailure(IResultBase result)
    {
        if (result.IsSuccess)
        {
            return null;
        }

        if (HasErrorType(result, _forbiddenErrorType))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        return HasErrorType(result, AiActionAccess.UnavailableErrorType) ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable) : null;
    }

    private static bool HasErrorType(IResultBase result, string errorType) =>
        result.IsFailed && result.Errors.Any(error => error.Metadata.TryGetValue(_errorTypeKey, out var type) && type?.ToString() == errorType);
}
