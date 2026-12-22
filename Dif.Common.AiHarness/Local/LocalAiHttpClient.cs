using System.Net.Http.Headers;

namespace Dif.Common.AiHarness.Local;

/// <summary>
/// The named HTTP client of the engine. The bearer credential is set here and nowhere else; the client has no logging handler, so the request line
/// and headers are never logged.
/// </summary>
public static class LocalAiHttpClient
{
    public const string EngineClientName = "ai-local-engine";

    public static void Configure(HttpClient client, LocalAiEngineOptions options)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(options);
        // A trailing slash keeps the relative paths of the adapter and the probe (v1/..., health) under any base path.
        client.BaseAddress = new Uri(options.Endpoint.TrimEnd('/') + "/", UriKind.Absolute);
        client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.ServiceCredential);
    }
}
