using Dif.Common.AiHarness.Application.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Dif.Common.AiHarness.Providers;

/// <summary>
/// Checks the endpoints of the built-in providers: each base address is an absolute URL, and an HTTP (non TLS) address is refused in Production, where
/// the key and the business context must travel over TLS. Development may point at a local stub over HTTP.
/// </summary>
public sealed class AiProvidersOptionsValidator(IHostEnvironment environment) : IValidateOptions<AiProvidersOptions>
{
    public ValidateOptionsResult Validate(string? name, AiProvidersOptions options)
    {
        var endpoints = new[] { ("Anthropic", options.Anthropic), ("OpenAi", options.OpenAi), ("Gemini", options.Gemini) };
        var problems = new List<string>();
        foreach (var (key, endpoint) in endpoints)
        {
            if (!Uri.TryCreate(endpoint.BaseUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                problems.Add($"Ai:Providers:{key}:BaseUrl must be an absolute http or https URL.");
            }
            else if (uri.Scheme == Uri.UriSchemeHttp && environment.IsProduction())
            {
                problems.Add($"Ai:Providers:{key}:BaseUrl must use https in Production.");
            }

            if (endpoint.TimeoutSeconds <= 0)
            {
                problems.Add($"Ai:Providers:{key}:TimeoutSeconds must be strictly positive.");
            }
        }

        return problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problems);
    }
}
