using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Dif.Common.AiHarness.Providers;

/// <summary>The built-in remote providers: Claude (Anthropic), OpenAI and Gemini, each with its own typed HTTP client.</summary>
public static class AiProviderRegistrationExtensions
{
    /// <summary>Adds Claude (Anthropic Messages API) with the <c>Ai:Providers:Anthropic</c> endpoint.</summary>
    public static AiProviderRegistrations AddAnthropic(this AiProviderRegistrations providers) =>
        providers.Register(AiBuiltInProviders.Anthropic, services =>
            AddRemote<AnthropicProviderAdapter>(services, options => options.Anthropic));

    /// <summary>Adds OpenAI (Responses API) with the <c>Ai:Providers:OpenAi</c> endpoint.</summary>
    public static AiProviderRegistrations AddOpenAi(this AiProviderRegistrations providers) =>
        providers.Register(AiBuiltInProviders.OpenAI, services =>
            AddRemote<OpenAiProviderAdapter>(services, options => options.OpenAi));

    /// <summary>Adds Google Gemini (generateContent API) with the <c>Ai:Providers:Gemini</c> endpoint.</summary>
    public static AiProviderRegistrations AddGemini(this AiProviderRegistrations providers) =>
        providers.Register(AiBuiltInProviders.Gemini, services =>
            AddRemote<GeminiProviderAdapter>(services, options => options.Gemini));

    /// <summary>
    /// Registers the typed client without any logging handler (the key must never reach a log) and the adapter as <see cref="IAiProviderAdapter"/>.
    /// The endpoint is read from the bound <see cref="AiProvidersOptions"/> at the first use of the client.
    /// </summary>
    private static void AddRemote<TAdapter>(IServiceCollection services, Func<AiProvidersOptions, AiProviderEndpointOptions> select)
        where TAdapter : class, IAiProviderAdapter
    {
        services.TryAddSingleton<IValidateOptions<AiProvidersOptions>, AiProvidersOptionsValidator>();
        services.AddHttpClient<TAdapter>((serviceProvider, client) =>
            {
                var endpoint = select(serviceProvider.GetRequiredService<IOptions<AiProvidersOptions>>().Value);
                // A trailing slash keeps the relative paths of the adapters (v1/..., v1beta/...) under any base path.
                client.BaseAddress = new Uri(endpoint.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
                client.Timeout = TimeSpan.FromSeconds(endpoint.TimeoutSeconds);
            })
            .RemoveAllLoggers();
        services.AddTransient<IAiProviderAdapter>(serviceProvider => serviceProvider.GetRequiredService<TAdapter>());
    }
}
