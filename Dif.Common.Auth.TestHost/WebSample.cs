namespace Dif.Common.Auth.TestHost;

using System.Globalization;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.TestHost.Web;
using Dif.Common.Auth.Web;
using Dif.Common.Auth.Web.Session;

/// <summary>
/// A complete small Blazor application on the web package only. The tests run it and the README quotes its regions, so the documentation
/// always compiles.
/// </summary>
public static class WebSample
{
    /// <param name="replace">Replaces services once all are registered, for the tests.</param>
    public static WebApplication Build(WebApplicationBuilder builder, Action<IServiceCollection>? replace = null)
    {
        #region snippet-web-registration
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddAuthWeb(builder.Configuration, options =>
        {
            options.ClientId = SampleClients.Web;
            options.Texts.Culture = CultureInfo.GetCultureInfo("fr");
        });
        #endregion

        #region snippet-web-client
        builder.Services.AddScoped(provider => new SampleApiClient(provider.CreateAuthenticatedHttpClient()));
        #endregion

        replace?.Invoke(builder.Services);
        var app = builder.Build();

        #region snippet-web-endpoints
        app.UseHttpsRedirection();
        app.UseAuthWeb();
        app.UseStaticFiles();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.MapAuthWeb();
        app.MapRazorComponents<SampleApp>().AddInteractiveServerRenderMode();
        #endregion

        return app;
    }

    /// <summary>The account client alone, for an application without the web session.</summary>
    public static IServiceCollection AddAccountClient(IServiceCollection services, Uri server)
    {
        #region snippet-client-registration
        services.AddHttpClient<IAuthClient, AuthClient>(client => client.BaseAddress = server);
        #endregion
        return services;
    }
}

/// <summary>An API client of the host: its requests carry the token of the signed-in user.</summary>
public sealed class SampleApiClient(HttpClient http)
{
    public Task<HttpResponseMessage> GetCallerAsync(CancellationToken ct = default) => http.GetAsync("/sample/caller", ct);
}
