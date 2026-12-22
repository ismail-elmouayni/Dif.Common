using Dif.Common.AiHarness.Application.Actions.DecideAiAction;
using Dif.Common.AiHarness.Application.Actions.GetAiAction;
using Dif.Common.AiHarness.Application.Actions.ListAiActions;
using Dif.Common.AiHarness.Application.Actions.ListPendingAiActions;
using Dif.Common.AiHarness.Application.Actions.RecheckAiAction;
using Dif.Common.AiHarness.Application.Chat.DeleteAiConversation;
using Dif.Common.AiHarness.Application.Chat.ListAiConversations;
using Dif.Common.AiHarness.Application.Chat.ListAiMessages;
using Dif.Common.AiHarness.Application.Chat.SendAiMessage;
using Dif.Common.AiHarness.Application.Chat.StartAiConversation;
using Dif.Common.AiHarness.Application.Chat.StopAiTurn;
using Dif.Common.AiHarness.Application.Local.GetLocalAiStatus;
using Dif.Common.AiHarness.Application.Mcp.GetMcpConsent;
using Dif.Common.AiHarness.Application.Mcp.ListMcpConnections;
using Dif.Common.AiHarness.Application.Mcp.RevokeMcpConnection;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Policy.GetAiPolicy;
using Dif.Common.AiHarness.Application.Policy.GetAiTenantStatus;
using Dif.Common.AiHarness.Application.Policy.ResumeAi;
using Dif.Common.AiHarness.Application.Policy.SuspendAi;
using Dif.Common.AiHarness.Application.Policy.UpdateAiPolicy;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.UseCaseHandling.Pipeline;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.Api;

/// <summary>
/// The tenant-scoped harness routes: policy and status, the action log, conversations and turns, pending actions and decisions, the local status and
/// the tenant's MCP connections. The tenant comes from the route only; the host adds its membership rules through
/// <see cref="AiRouteOptions.ConfigureTenantEndpoints"/>.
/// </summary>
public static class AiTenantEndpoints
{
    public static IEndpointRouteBuilder MapAiTenantEndpoints(this IEndpointRouteBuilder app, AiRouteOptions routes)
    {
        var tenant = app.MapGroup(AiEndpointSupport.TenantPrefix(routes)).RequireAuthorization();
        routes.ConfigureTenantEndpoints?.Invoke(tenant);
        // The package's own membership rule, after the host's filters: a non-member is refused with 403 whatever the host configured.
        tenant.AddEndpointFilter<AiTenantMembershipFilter>();
        MapStatusAndPolicy(tenant, routes);
        MapConversations(tenant, routes);
        MapActions(tenant, routes);
        MapLocal(tenant, routes);
        MapTenantMcp(tenant, routes);
        return app;
    }

    /// <summary>Names the operation and applies the host's per-operation conventions (<see cref="AiRouteOptions.ConfigureOperation"/>).</summary>
    private static RouteHandlerBuilder WithOperation(this RouteHandlerBuilder endpoint, AiRouteOptions routes, string operationName)
    {
        endpoint.WithName(operationName);
        routes.ApplyOperation(operationName, endpoint);
        return endpoint;
    }

    private static void MapStatusAndPolicy(RouteGroupBuilder tenant, AiRouteOptions routes)
    {
        tenant.MapGet("/status", (HttpContext http, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<GetAiTenantStatusQuery, AiTenantStatusResponse>(mediator, new GetAiTenantStatusQuery(AiEndpointSupport.TenantOf(http, routes)), ct))
            .WithOperation(routes, "GetAiCompanyStatus").WithTags("Ai").WithSummary("AI status of the tenant: enabled, suspended, and what is offered");

        tenant.MapGet("/policy", (HttpContext http, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<GetAiPolicyQuery, AiPolicyResponse>(mediator, new GetAiPolicyQuery(AiEndpointSupport.TenantOf(http, routes)), ct))
            .WithOperation(routes, "GetAiPolicy").WithTags("Ai").WithSummary("The tenant AI policy: providers, rules by family and level, MCP permission");

        tenant.MapPut("/policy", (HttpContext http, UpdateAiPolicyRequest request, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<UpdateAiPolicyCommand, AiPolicyResponse>(
                    mediator,
                    new UpdateAiPolicyCommand(AiEndpointSupport.TenantOf(http, routes), request.Enabled, request.AllowedProviders, request.Rules, request.AllowExternalMcpClients),
                    ct))
            .WithOperation(routes, "UpdateAiPolicy").WithTags("Ai").WithSummary("Replace the tenant AI policy (version checked)");

        tenant.MapPost("/policy/suspend", (HttpContext http, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<SuspendAiCommand, AiPolicyResponse>(mediator, new SuspendAiCommand(AiEndpointSupport.TenantOf(http, routes)), ct))
            .WithOperation(routes, "SuspendAi").WithTags("Ai").WithSummary("Suspend the AI of the tenant: no turn and no tool call");

        tenant.MapPost("/policy/resume", (HttpContext http, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<ResumeAiCommand, AiPolicyResponse>(mediator, new ResumeAiCommand(AiEndpointSupport.TenantOf(http, routes)), ct))
            .WithOperation(routes, "ResumeAi").WithTags("Ai").WithSummary("Resume the AI of the tenant");

        tenant.MapGet("/actions", (HttpContext http, Guid? userId, string? status, string? accessMode, IMediator mediator, CancellationToken ct, bool withFindings = false, int page = 1, int pageSize = 20) =>
                AiEndpointSupport.SendAsync<ListAiActionsQuery, AiPagedResponse<AiActionAuditResponse>>(
                    mediator,
                    new ListAiActionsQuery(AiEndpointSupport.TenantOf(http, routes), userId, status, accessMode, withFindings, page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize),
                    ct))
            .WithOperation(routes, "ListAiActions").WithTags("Ai").WithSummary("The AI action log of the tenant, paged, with the access mode filter");
    }

    private static void MapConversations(RouteGroupBuilder tenant, AiRouteOptions routes)
    {
        tenant.MapGet("/conversations", (HttpContext http, IMediator mediator, CancellationToken ct, int page = 1, int pageSize = 20) =>
                AiEndpointSupport.SendAsync<ListAiConversationsQuery, AiPagedResponse<AiConversationResponse>>(
                    mediator, new ListAiConversationsQuery(AiEndpointSupport.TenantOf(http, routes), page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize), ct))
            .WithOperation(routes, "ListAiConversations").WithTags("Ai").WithSummary("The caller's conversations of the tenant, paged");

        tenant.MapPost("/conversations", async Task<IResult> (HttpContext http, StartAiConversationRequest? request, IMediator mediator, CancellationToken ct) =>
            {
                var result = await mediator.SendAsync<StartAiConversationCommand, AiConversationResponse>(
                    new StartAiConversationCommand(AiEndpointSupport.TenantOf(http, routes), request?.Provider), ct);
                return result.IsFailed
                    ? result.ToAiResult()
                    : Results.Created($"/{routes.TenantSegment}/{AiEndpointSupport.TenantOf(http, routes):D}/ai/conversations/{result.Value.Id}", result.Value);
            })
            .WithOperation(routes, "StartAiConversation").WithTags("Ai").WithSummary("Start a conversation with the caller's active connection");

        tenant.MapDelete("/conversations/{conversationId:guid}", (HttpContext http, Guid conversationId, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync(mediator, new DeleteAiConversationCommand(AiEndpointSupport.TenantOf(http, routes), conversationId), ct))
            .WithOperation(routes, "DeleteAiConversation").WithTags("Ai").WithSummary("Delete a conversation and its messages");

        tenant.MapGet("/conversations/{conversationId:guid}/messages", (HttpContext http, Guid conversationId, DateTimeOffset? after, IMediator mediator, CancellationToken ct, int page = 1, int pageSize = 50) =>
                AiEndpointSupport.SendAsync<ListAiMessagesQuery, AiPagedResponse<AiMessageResponse>>(
                    mediator, new ListAiMessagesQuery(AiEndpointSupport.TenantOf(http, routes), conversationId, after, page <= 0 ? 1 : page, pageSize <= 0 ? 50 : pageSize), ct))
            .WithOperation(routes, "ListAiMessages").WithTags("Ai").WithSummary("The messages of a conversation, paged; 'after' (ISO 8601) keeps only the messages created later than that instant");

        tenant.MapPost("/conversations/{conversationId:guid}/messages", (HttpContext http, Guid conversationId, SendAiMessageRequest request, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<SendAiMessageCommand, AiTurnResponse>(
                    mediator, new SendAiMessageCommand(AiEndpointSupport.TenantOf(http, routes), conversationId, request.Text), ct))
            .WithOperation(routes, "SendAiMessage").WithTags("Ai").WithSummary("Send a message: one turn with the tool-call loop");

        // The stop is accepted, not done: the running turn stops after its current step, so a success is 202 Accepted (as Compta.AI answered).
        tenant.MapPost("/conversations/{conversationId:guid}/stop", (HttpContext http, Guid conversationId, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.AcceptedAsync(mediator, new StopAiTurnCommand(AiEndpointSupport.TenantOf(http, routes), conversationId), ct))
            .WithOperation(routes, "StopAiTurn").WithTags("Ai").WithSummary("Ask the running turn of a conversation to stop")
            .Produces(StatusCodes.Status202Accepted);
    }

    private static void MapActions(RouteGroupBuilder tenant, AiRouteOptions routes)
    {
        tenant.MapGet("/actions/pending", (HttpContext http, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<ListPendingAiActionsQuery, PendingAiActionsResponse>(mediator, new ListPendingAiActionsQuery(AiEndpointSupport.TenantOf(http, routes)), ct))
            .WithOperation(routes, "ListPendingAiActions").WithTags("Ai").WithSummary("Actions waiting for a human confirmation");

        tenant.MapGet("/actions/{actionId:guid}", (HttpContext http, Guid actionId, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<GetAiActionQuery, AiActionResponse>(mediator, new GetAiActionQuery(AiEndpointSupport.TenantOf(http, routes), actionId), ct))
            .WithOperation(routes, "GetAiAction").WithTags("Ai").WithSummary("One action with its states and its review");

        tenant.MapPost("/actions/{actionId:guid}/decision", (HttpContext http, Guid actionId, DecideAiActionRequest request, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<DecideAiActionCommand, AiActionResponse>(
                    mediator, new DecideAiActionCommand(AiEndpointSupport.TenantOf(http, routes), actionId, request.Approve, request.AttestAccuracy), ct))
            .WithOperation(routes, "DecideAiAction").WithTags("Ai").WithSummary("Confirm or refuse a pending action (re-checked before execution)");

        tenant.MapPost("/actions/{actionId:guid}/recheck", (HttpContext http, Guid actionId, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<RecheckAiActionCommand, AiActionResponse>(mediator, new RecheckAiActionCommand(AiEndpointSupport.TenantOf(http, routes), actionId), ct))
            .WithOperation(routes, "RecheckAiAction").WithTags("Ai").WithSummary("Re-check a pending action against its target state");
    }

    private static void MapLocal(RouteGroupBuilder tenant, AiRouteOptions routes)
    {
        tenant.MapGet("/local/status", (HttpContext http, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<GetLocalAiStatusQuery, LocalAiStatusResponse>(mediator, new GetLocalAiStatusQuery(AiEndpointSupport.TenantOf(http, routes)), ct))
            .WithOperation(routes, "GetLocalAiStatus").WithTags("Ai").WithSummary("State of the local assistant for the tenant. Grants no right.");
    }

    private static void MapTenantMcp(RouteGroupBuilder tenant, AiRouteOptions routes)
    {
        tenant.MapGet("/mcp/connections", (HttpContext http, IMediator mediator, CancellationToken ct, int page = 1, int pageSize = 20) =>
                AiEndpointSupport.SendAsync<ListMcpConnectionsQuery, AiPagedResponse<McpConnectionResponse>>(
                    mediator, new ListMcpConnectionsQuery(AiEndpointSupport.TenantOf(http, routes), page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize), ct))
            .WithOperation(routes, "ListCompanyMcpConnections").WithTags("Ai").WithSummary("The external MCP connections of the tenant, paged. Never a token.");
    }
}
