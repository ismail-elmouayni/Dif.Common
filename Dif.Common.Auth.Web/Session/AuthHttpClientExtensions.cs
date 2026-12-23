namespace Dif.Common.Auth.Web.Session;

using Microsoft.Extensions.DependencyInjection;

public static class AuthHttpClientExtensions
{
    /// <summary>
    /// Creates the HTTP client of one circuit for the API: it carries the access token of the signed-in user and refreshes it when needed. The
    /// handlers of <see cref="IHttpClientFactory"/> do not live in the scope of the circuit, so the chain is built here, from a scoped registration.
    /// </summary>
    /// <param name="decorate">Adds a handler of the host around the one that signs the requests.</param>
    public static HttpClient CreateAuthenticatedHttpClient(this IServiceProvider provider, Func<HttpMessageHandler, HttpMessageHandler>? decorate = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var connection = provider.GetRequiredService<AuthApiConnection>();
        HttpMessageHandler handler = new BearerTokenHandler(provider.GetRequiredService<CircuitTokenProvider>(), provider.GetRequiredService<OidcTokenRefresher>())
        {
            InnerHandler = connection.Handler,
        };

        // The connections are shared, so a client must not dispose them.
        return new HttpClient(decorate?.Invoke(handler) ?? handler, disposeHandler: false) { BaseAddress = connection.Address };
    }
}
