using Dif.Common.AiHarness.Api;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Hosting;
using Dif.Common.UseCaseHandling.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Dif.Common.AiHarness.Tests.Hosting;

/// <summary>Builds a web application with the harness mapped (no run, no ports) and returns its route endpoints: the scenarios of the route conventions.</summary>
public sealed class AiHarnessEndpointFixture
{
    private readonly List<Action<AiRouteOptions>> _routeSetup = [];

    /// <summary>Adds a marker convention to one tenant operation.</summary>
    public AiHarnessEndpointFixture WithOperationMarker(string operationName, object marker)
    {
        _routeSetup.Add(routes => routes.ConfigureOperation(operationName, builder => builder.WithMetadata(marker)));
        return this;
    }

    /// <summary>Maps the harness routes and returns every route endpoint of the application.</summary>
    public IReadOnlyList<RouteEndpoint> MapEndpoints()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Services.AddMediatorPipeline(typeof(AiHarnessRegistration).Assembly);
        builder.Services.AddAiHarness(builder.Configuration, options =>
        {
            foreach (var setup in _routeSetup)
            {
                setup(options.Routes);
            }
        });
        var app = builder.Build();
        app.MapAiHarness();
        return ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().ToList();
    }
}
