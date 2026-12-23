namespace Dif.Common.Auth.Api;

using Dif.Common.Auth.Application.ChangePassword;
using Dif.Common.Auth.Application.ConfirmEmail;
using Dif.Common.Auth.Application.RegisterUser;
using Dif.Common.Auth.Application.RequestPasswordReset;
using Dif.Common.Auth.Application.ResetPassword;
using Dif.Common.Auth.Application.SignOut;
using Dif.Common.Auth.Contracts;
using Dif.Common.UseCaseHandling.AspNet;
using Dif.Common.UseCaseHandling.Pipeline;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

/// <summary>
/// Account lifecycle endpoints. Registration, confirmation, and reset are anonymous and
/// rate-limited; change-password and sign-out require an authenticated caller.
/// </summary>
internal static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app, AuthServerOptions options)
    {
        app.MapPost(
                "/auth/register",
                async Task<IResult> (RegisterUserRequest request, IMediator mediator, CancellationToken cancellationToken) =>
                {
                    var result = await mediator.SendAsync<RegisterUserCommand, RegisterUserResponse>(
                        new RegisterUserCommand(request.Email, request.Password, request.DisplayName),
                        cancellationToken);
                    return result.ToHttpResult();
                })
            .AllowAnonymous()
            .WithName("RegisterUser")
            .WithTags("Auth")
            .Produces<RegisterUserResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapPost(
                "/auth/confirm-email",
                async Task<IResult> (ConfirmEmailRequest request, IMediator mediator, CancellationToken cancellationToken) =>
                {
                    var result = await mediator.SendAsync(new ConfirmEmailCommand(request.UserId, request.Token), cancellationToken);
                    return result.ToHttpResult();
                })
            .AllowAnonymous()
            .WithName("ConfirmEmail")
            .WithTags("Auth")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapPost(
                "/auth/password-reset/request",
                async Task<IResult> (RequestPasswordResetRequest request, IMediator mediator, CancellationToken cancellationToken) =>
                {
                    var result = await mediator.SendAsync<RequestPasswordResetCommand, RequestPasswordResetResponse>(
                        new RequestPasswordResetCommand(request.Email),
                        cancellationToken);
                    return result.ToHttpResult();
                })
            .AllowAnonymous()
            .AddEndpointFilter(_noStore)
            .WithName("RequestPasswordReset")
            .WithTags("Auth")
            .Produces<RequestPasswordResetResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapPost(
                "/auth/password-reset/confirm",
                async Task<IResult> (ResetPasswordRequest request, IMediator mediator, CancellationToken cancellationToken) =>
                {
                    var result = await mediator.SendAsync(
                        new ResetPasswordCommand(request.Email, request.Token, request.NewPassword, request.ConfirmPassword),
                        cancellationToken);
                    return result.ToHttpResult();
                })
            .AllowAnonymous()
            .AddEndpointFilter(_noStore)
            .WithName("ConfirmPasswordReset")
            .WithTags("Auth")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapPost(
                "/auth/change-password",
                async Task<IResult> (ChangePasswordRequest request, IMediator mediator, CancellationToken cancellationToken) =>
                {
                    var result = await mediator.SendAsync(
                        new ChangePasswordCommand(request.CurrentPassword, request.NewPassword),
                        cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAccountPolicy(options)
            .WithName("ChangePassword")
            .WithTags("Auth")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapPost(
                "/auth/sign-out",
                async Task<IResult> (IMediator mediator, CancellationToken cancellationToken) =>
                {
                    var result = await mediator.SendAsync(new SignOutCommand(), cancellationToken);
                    return result.ToHttpResult();
                })
            .RequireAccountPolicy(options)
            .WithName("SignOut")
            .WithTags("Auth")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static TBuilder RequireAccountPolicy<TBuilder>(this TBuilder endpoint, AuthServerOptions options)
        where TBuilder : IEndpointConventionBuilder =>
        options.AccountPolicy is null ? endpoint.RequireAuthorization() : endpoint.RequireAuthorization(options.AccountPolicy);

    /// <summary>Reset requests and responses carry addresses and single-use links: no cache keeps them.</summary>
    private static readonly Func<EndpointFilterInvocationContext, EndpointFilterDelegate, ValueTask<object?>> _noStore = async (context, next) =>
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        return await next(context);
    };
}
