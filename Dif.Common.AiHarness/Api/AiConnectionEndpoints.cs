using Dif.Common.AiHarness.Application.Connections.DeleteAiConnection;
using Dif.Common.AiHarness.Application.Connections.GetAiProviders;
using Dif.Common.AiHarness.Application.Connections.ListAiConnectionModels;
using Dif.Common.AiHarness.Application.Connections.ListAiConnections;
using Dif.Common.AiHarness.Application.Connections.ListAiModels;
using Dif.Common.AiHarness.Application.Connections.RefreshAiConnectionModels;
using Dif.Common.AiHarness.Application.Connections.SaveAiConnection;
using Dif.Common.AiHarness.Application.Connections.SetActiveAiConnection;
using Dif.Common.AiHarness.Application.Connections.TestAiConnection;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Pipeline;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Dif.Common.AiHarness.Api;

/// <summary>
/// Personal AI connections. Every route is authenticated and user-scoped: a connection is the caller's own, and the key is never returned, only its
/// hint. The provider model list is the live list for the caller's key, cached on the connection.
/// </summary>
public static class AiConnectionEndpoints
{
    public static IEndpointRouteBuilder MapAiConnectionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/ai/providers", (IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<GetAiProvidersQuery, IReadOnlyList<AiProviderOnboardingResponse>>(mediator, new GetAiProvidersQuery(), ct))
           .RequireAuthorization().WithName("ListAiProviders").WithTags("Ai")
           .WithSummary("Onboarding metadata of each provider: key page, key format hint and billing notice");

        app.MapGet("/ai/models", (IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<ListAiModelsQuery, IReadOnlyList<AiModelResponse>>(mediator, new ListAiModelsQuery(), ct))
           .RequireAuthorization().WithName("ListAiModels").WithTags("Ai")
           .WithSummary("List the optional catalog labels and pre-flags (the live list is per connection)");

        app.MapGet("/ai/connections", (IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<ListAiConnectionsQuery, IReadOnlyList<AiConnectionResponse>>(mediator, new ListAiConnectionsQuery(), ct))
           .RequireAuthorization().WithName("ListAiConnections").WithTags("Ai")
           .WithSummary("List the caller's AI connections, with the key hint only");

        app.MapGet("/ai/connections/{provider}/models", (string provider, AiProviderCatalog catalog, IMediator mediator, CancellationToken ct) =>
                WithProvider(catalog, provider, parsed => AiEndpointSupport.SendAsync<ListAiConnectionModelsQuery, AiConnectionModelsResponse>(
                    mediator, new ListAiConnectionModelsQuery(parsed), ct)))
           .RequireAuthorization().WithName("ListAiConnectionModels").WithTags("Ai")
           .WithSummary("The provider model list for the caller's key, with each model's compatibility (cached)");

        app.MapPost("/ai/connections/{provider}/models/refresh", (string provider, AiProviderCatalog catalog, IMediator mediator, CancellationToken ct) =>
                WithProvider(catalog, provider, parsed => AiEndpointSupport.SendAsync<RefreshAiConnectionModelsCommand, AiConnectionModelsResponse>(
                    mediator, new RefreshAiConnectionModelsCommand(parsed), ct)))
           .RequireAuthorization().WithName("RefreshAiConnectionModels").WithTags("Ai")
           .WithSummary("Read the provider model list again with the stored key");

        app.MapPut("/ai/connections/{provider}", (string provider, SaveAiConnectionRequest request, AiProviderCatalog catalog, IMediator mediator, CancellationToken ct) =>
                WithProvider(catalog, provider, parsed => AiEndpointSupport.SendAsync<SaveAiConnectionCommand, AiConnectionResponse>(
                    mediator,
                    new SaveAiConnectionCommand(parsed, request.ApiKey, request.ModelId, request.MonthlyTokenBudget, request.AcceptDataSharing),
                    ct)))
           .RequireAuthorization().WithName("SaveAiConnection").WithTags("Ai")
           .WithSummary("Save the caller's key for a provider: it is encrypted; it is never returned");

        app.MapPost("/ai/connections/{provider}/test", (string provider, string? modelId, AiProviderCatalog catalog, IMediator mediator, CancellationToken ct) =>
                WithProvider(catalog, provider, parsed => AiEndpointSupport.SendAsync<TestAiConnectionCommand, AiConnectionTestResponse>(
                    mediator, new TestAiConnectionCommand(parsed, modelId), ct)))
           .RequireAuthorization().WithName("TestAiConnection").WithTags("Ai")
           .WithSummary("Test one model (query modelId, default the selected one): list, then one tool-call probe with no business data");

        app.MapPost("/ai/connections/{provider}/activate", (string provider, AiProviderCatalog catalog, IMediator mediator, CancellationToken ct) =>
                WithProvider(catalog, provider, parsed => AiEndpointSupport.SendAsync<SetActiveAiConnectionCommand, AiConnectionResponse>(mediator, new SetActiveAiConnectionCommand(parsed), ct)))
           .RequireAuthorization().WithName("ActivateAiConnection").WithTags("Ai")
           .WithSummary("Make one connection the active one of the caller");

        app.MapDelete("/ai/connections/{provider}", (string provider, AiProviderCatalog catalog, IMediator mediator, CancellationToken ct) =>
                WithProvider(catalog, provider, parsed => AiEndpointSupport.SendAsync(mediator, new DeleteAiConnectionCommand(parsed), ct)))
           .RequireAuthorization().WithName("DeleteAiConnection").WithTags("Ai")
           .WithSummary("Delete the caller's key for a provider");

        return app;
    }

    /// <summary>An unknown provider is a 400 with the route parameter named, never a silent default.</summary>
    private static Task<IResult> WithProvider(AiProviderCatalog catalog, string value, Func<AiProviderId, Task<IResult>> next) =>
        AiProviderId.TryParse(value, out var provider) && catalog.TryGet(provider, out _)
            ? next(provider)
            : Task.FromResult(AiEndpointSupport.InvalidValue("provider", value));

}
