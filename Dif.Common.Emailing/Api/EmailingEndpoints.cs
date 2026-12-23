namespace Dif.Common.Emailing.Api;

using System.Globalization;
using Dif.Common.Emailing.Application;
using Dif.Common.UseCaseHandling.AspNet;
using Dif.Common.UseCaseHandling.Pipeline;
using Dif.Common.Emailing.Application.Server.CheckEmailServer;
using Dif.Common.Emailing.Application.Server.ClearEmailServerOverride;
using Dif.Common.Emailing.Application.Server.GetEmailServer;
using Dif.Common.Emailing.Application.Server.SendTestEmail;
using Dif.Common.Emailing.Application.Server.UpdateEmailServer;
using Dif.Common.Emailing.Application.Templates.GetEmailTemplate;
using Dif.Common.Emailing.Application.Templates.ListEmailTemplates;
using Dif.Common.Emailing.Application.Templates.PreviewEmailTemplate;
using Dif.Common.Emailing.Application.Templates.UpdateEmailTemplate;
using Dif.Common.Emailing.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Test-only operator API for templates and the SMTP configuration. Mapped only when <c>Emailing:TestApi:Enabled</c> is set, and every
/// route requires the policy of <see cref="EmailingOptions.ApiPolicy"/>. Responses are never cached. Write-only secrets are accepted but never returned.
/// </summary>
public static class EmailingEndpoints
{
    public const string TestEmailCorrelationHeader = "X-Correlation-Id";

    /// <summary>The first segment of every route, also used by <see cref="EmailingRateLimits"/>.</summary>
    public const string RoutePrefix = "/emailing";

    /// <summary>
    /// Maps the operator API, or nothing when it is disabled (the routes then answer 404). When it is enabled, the start is refused outside the
    /// local environments, without an authorization policy and without the caller of the host.
    /// </summary>
    public static IEndpointRouteBuilder MapEmailingApi(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var services = app.ServiceProvider;
        var configuration = services.GetRequiredService<IConfiguration>();
        if (!EmailingApiGuard.IsEnabled(configuration))
        {
            return app;
        }

        var options = services.GetRequiredService<EmailingOptions>();
        EmailingApiGuard.ThrowIfEnabledOutsideLocal(configuration, services.GetRequiredService<IHostEnvironment>(), options.LocalEnvironments);
        MapRoutes(app, PolicyOf(options, services));
        return app;
    }

    private static string PolicyOf(EmailingOptions options, IServiceProvider services)
    {
        if (string.IsNullOrWhiteSpace(options.ApiPolicy))
        {
            throw new InvalidOperationException($"{EmailingApiGuard.EnabledKey} needs an authorization policy: set {nameof(EmailingOptions)}.{nameof(EmailingOptions.ApiPolicy)}.");
        }

        using var scope = services.CreateScope();
        if (scope.ServiceProvider.GetRequiredService<IEmailingCaller>() is UnavailableEmailingCaller)
        {
            throw new InvalidOperationException($"{EmailingApiGuard.EnabledKey} needs the caller of the host: register {nameof(IEmailingCaller)}.");
        }

        return options.ApiPolicy;
    }

    private static void MapRoutes(IEndpointRouteBuilder app, string policy)
    {
        var group = app.MapGroup(RoutePrefix)
            .RequireAuthorization(policy)
            .WithTags("Emailing")
            .AddEndpointFilter(async (context, next) =>
            {
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                return await next(context);
            });

        group.MapGet(
                "/templates",
                async Task<IResult> (IMediator mediator, CancellationToken cancellationToken) =>
                    (await mediator.SendAsync<ListEmailTemplatesQuery, IReadOnlyList<EmailTemplateResponse>>(new ListEmailTemplatesQuery(), cancellationToken))
                    .ToHttpResult())
            .WithName("ListEmailTemplates")
            .Produces<IReadOnlyList<EmailTemplateResponse>>(StatusCodes.Status200OK);

        group.MapGet(
                "/templates/{id}",
                async Task<IResult> (string id, IMediator mediator, CancellationToken cancellationToken) =>
                    (await mediator.SendAsync<GetEmailTemplateQuery, EmailTemplateResponse>(new GetEmailTemplateQuery(id), cancellationToken)).ToHttpResult())
            .WithName("GetEmailTemplate")
            .Produces<EmailTemplateResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut(
                "/templates/{id}",
                async Task<IResult> (
                    string id,
                    UpdateEmailTemplateRequest request,
                    HttpContext http,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    // The version the operator edited comes from the body or If-Match; without either the update is refused (428).
                    var version = request.Version ?? ParseIfMatch(http.Request.Headers.IfMatch.ToString());
                    if (version is null)
                    {
                        return Results.Problem(statusCode: StatusCodes.Status428PreconditionRequired, title: "A template version is required in the body or If-Match.");
                    }

                    var result = await mediator.SendAsync<UpdateEmailTemplateCommand, EmailTemplateResponse>(
                        new UpdateEmailTemplateCommand(id, version, request.Name, request.Subject, request.TextBody, request.HtmlBody, request.RequiredKeys),
                        cancellationToken);
                    return result.ToHttpResult();
                })
            .WithName("UpdateEmailTemplate")
            .Produces<EmailTemplateResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired);

        group.MapPost(
                "/templates/{id}/preview",
                async Task<IResult> (
                    string id,
                    PreviewEmailTemplateRequest request,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                    (await mediator.SendAsync<PreviewEmailTemplateQuery, RenderedEmailResponse>(
                        new PreviewEmailTemplateQuery(id, request.Values),
                        cancellationToken)).ToHttpResult())
            .WithName("PreviewEmailTemplate")
            .Produces<RenderedEmailResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet(
                "/server",
                async Task<IResult> (IMediator mediator, CancellationToken cancellationToken) =>
                    (await mediator.SendAsync<GetEmailServerQuery, EmailServerResponse>(new GetEmailServerQuery(), cancellationToken)).ToHttpResult())
            .WithName("GetEmailServer")
            .Produces<EmailServerResponse>(StatusCodes.Status200OK);

        group.MapPut(
                "/server",
                async Task<IResult> (UpdateEmailServerRequest request, IMediator mediator, CancellationToken cancellationToken) =>
                    (await mediator.SendAsync<UpdateEmailServerCommand, EmailServerResponse>(
                        new UpdateEmailServerCommand(
                            request.Host,
                            request.Port,
                            request.SecureSocket,
                            request.UserName,
                            request.Password,
                            request.ClearCredentials,
                            request.FromAddress,
                            request.PublicBaseUrl),
                        cancellationToken)).ToHttpResult())
            .WithName("UpdateEmailServer")
            .Produces<EmailServerResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapDelete(
                "/server/override",
                async Task<IResult> (IMediator mediator, CancellationToken cancellationToken) =>
                    (await mediator.SendAsync(new ClearEmailServerOverrideCommand(), cancellationToken)).ToHttpResult())
            .WithName("ClearEmailServerOverride")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost(
                "/server/check",
                async Task<IResult> (IMediator mediator, CancellationToken cancellationToken) =>
                    (await mediator.SendAsync<CheckEmailServerCommand, EmailServerCheckResponse>(new CheckEmailServerCommand(), cancellationToken))
                    .ToHttpResult())
            .WithName("CheckEmailServer")
            .Produces<EmailServerCheckResponse>(StatusCodes.Status200OK);

        group.MapPost(
                "/server/test",
                async Task<IResult> (SendTestEmailRequest request, HttpContext http, IMediator mediator, CancellationToken cancellationToken) =>
                {
                    var result = await mediator.SendAsync<SendTestEmailCommand, SendTestEmailResponse>(
                        new SendTestEmailCommand(request.To, request.TemplateId),
                        cancellationToken);
                    if (result.IsSuccess)
                    {
                        http.Response.Headers[TestEmailCorrelationHeader] = result.Value.CorrelationId;
                    }

                    return result.ToHttpResult();
                })
            .WithName("SendTestEmail")
            .Produces<SendTestEmailResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);
    }

    private static int? ParseIfMatch(string value)
    {
        var trimmed = value.Trim().Trim('"');
        return int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var version) ? version : null;
    }
}
