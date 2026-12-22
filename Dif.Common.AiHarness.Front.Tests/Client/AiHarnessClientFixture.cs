using System.Net;
using System.Text;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.Texts;
using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.Front.Tests.Client;

/// <summary>
/// Owns the HTTP stub and the client construction of the harness client tests. Test classes only state the answer and call the client through
/// <see cref="AiHarnessClientScenario.ActAsync{TResult}"/>.
/// </summary>
public sealed class AiHarnessClientFixture
{
    public static readonly Guid TenantId = new("6f0c3e52-2a7d-4f5b-9c1e-3b8a7d2e1f40");

    public AiHarnessClientScenario CreateClient() => new();
}

/// <summary>The fluent scenario: <c>With…</c> states the answer and the options, <c>ActAsync</c> runs one call and records the request.</summary>
public sealed class AiHarnessClientScenario
{
    private readonly AiHarnessClientOptions _options = new();
    private HttpStatusCode _status = HttpStatusCode.OK;
    private string? _body;
    private Exception? _failure;
    private bool _hangUntilCancelled;

    public string? RequestLine { get; private set; }

    public string? RequestBody { get; private set; }

    public AiHarnessClientScenario WithAnswer(HttpStatusCode status, string? body = null)
    {
        _status = status;
        _body = body;
        return this;
    }

    public AiHarnessClientScenario WithFailure(Exception failure)
    {
        _failure = failure;
        return this;
    }

    /// <summary>The server never answers: the request waits until it is cancelled.</summary>
    public AiHarnessClientScenario WithoutAnswer()
    {
        _hangUntilCancelled = true;
        return this;
    }

    public AiHarnessClientScenario WithTenantSegment(string segment)
    {
        _options.TenantSegment = segment;
        return this;
    }

    public AiHarnessClientScenario WithTurnTimeout(TimeSpan timeout)
    {
        _options.TurnTimeout = timeout;
        return this;
    }

    /// <summary>Runs one call of the client against the stub and returns its result.</summary>
    public async Task<TResult> ActAsync<TResult>(Func<IAiHarnessClient, Task<TResult>> call)
    {
        var handler = new StubHttpMessageHandler(this);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") };
        var client = new AiHarnessClient(http, _options);
        var result = await call(client);
        RequestLine = handler.RequestLine;
        RequestBody = handler.RequestBody;
        return result;
    }

    /// <summary>Builds the host registration with the stub handler and returns the root provider.</summary>
    public IServiceProvider ResolveFromRegistrationProvider(Action<AiHarnessClientOptions>? configure = null)
    {
        var services = new ServiceCollection();
        var http = new HttpClient(new StubHttpMessageHandler(this)) { BaseAddress = new Uri("https://api.test/") };
        services.AddAiHarnessClient(_ => http, options =>
        {
            options.TenantSegment = _options.TenantSegment;
            options.TurnTimeout = _options.TurnTimeout;
            configure?.Invoke(options);
        });
        return services.BuildServiceProvider();
    }

    /// <summary>The texts of the registration with the host options applied.</summary>
    public IAiTexts ResolveTexts(Action<AiHarnessClientOptions> configure) =>
        (IAiTexts)ResolveFromRegistrationProvider(configure).GetService(typeof(IAiTexts))!;

    private sealed class StubHttpMessageHandler(AiHarnessClientScenario scenario) : HttpMessageHandler
    {
        public string? RequestLine { get; private set; }

        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestLine = $"{request.Method} {request.RequestUri!.PathAndQuery}";
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

            if (scenario._failure is { } failure)
            {
                throw failure;
            }

            if (scenario._hangUntilCancelled)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            var response = new HttpResponseMessage(scenario._status);
            if (scenario._body is not null)
            {
                response.Content = new StringContent(scenario._body, Encoding.UTF8, "application/json");
            }

            return response;
        }
    }
}
