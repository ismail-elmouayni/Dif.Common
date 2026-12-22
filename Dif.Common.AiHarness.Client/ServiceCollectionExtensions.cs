using Dif.Common.AiHarness.Client.Session;
using Dif.Common.AiHarness.Client.Texts;
using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.Client;

/// <summary>Registration of the harness client in a host (Blazor, MAUI).</summary>
public static class AiHarnessClientServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IAiHarnessClient"/> over the host's authenticated <see cref="HttpClient"/> (<paramref name="httpClient"/> is resolved per
    /// scope), <see cref="IAiTexts"/> and the <see cref="AiChatSession"/> state. <paramref name="configure"/> sets the tenant segment, the turn
    /// timeout and the host texts (<see cref="AiHarnessClientOptions.Texts"/>); the texts read the host resources when they are resolved.
    /// </summary>
    public static IServiceCollection AddAiHarnessClient(
        this IServiceCollection services,
        Func<IServiceProvider, HttpClient> httpClient,
        Action<AiHarnessClientOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(httpClient);

        var options = new AiHarnessClientOptions();
        configure?.Invoke(options);

        services.AddSingleton<IAiTexts>(new AiTexts(options.Texts));
        services.AddScoped<IAiHarnessClient>(provider => new AiHarnessClient(httpClient(provider), options));
        services.AddScoped<AiChatSession>();
        return services;
    }
}
