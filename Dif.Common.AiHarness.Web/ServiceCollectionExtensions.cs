using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.Web;

/// <summary>
/// Registration of the screens in a Blazor host. The host also calls <c>AddAiHarnessClient</c> (the API client and the texts) and registers its
/// <see cref="IAiWebHost"/>; the screens then resolve everything through dependency injection and add no service of their own.
/// </summary>
public static class AiHarnessWebServiceCollectionExtensions
{
    /// <summary>Registers the screen options (<see cref="AiHarnessWebOptions"/>) and the ViewModel options they carry.</summary>
    /// <param name="services">The host services.</param>
    /// <param name="configure">Sets the local provider identifier, the timings and the optional templates.</param>
    public static IServiceCollection AddAiHarnessWeb(this IServiceCollection services, Action<AiHarnessWebOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = new AiHarnessWebOptions();
        configure?.Invoke(options);
        services.AddSingleton(options);
        services.AddSingleton(options.ViewModel);
        return services;
    }
}
