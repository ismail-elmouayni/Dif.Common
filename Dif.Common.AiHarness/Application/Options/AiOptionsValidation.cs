using Dif.Common.AiHarness.Application.Options;

namespace Dif.Common.AiHarness.Application.Options;

/// <summary>
/// Startup rules of the bound <c>Ai:*</c> sections. Disabled sections are not checked, so the host starts without any MCP or local configuration.
/// Enabled MCP options need absolute URLs (HTTPS unless the host turns <see cref="AiMcpOptions.RequireHttps"/> off) and strictly positive limits.
/// </summary>
public static class AiOptionsValidation
{
    public static IReadOnlyList<string> ValidateLimits(AiLimitsOptions limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        var errors = new List<string>();
        Positive(limits.MaxToolCallsPerTurn, "Limits:MaxToolCallsPerTurn", errors);
        Positive(limits.TurnTimeoutSeconds, "Limits:TurnTimeoutSeconds", errors);
        Positive(limits.ToolResultMaxChars, "Limits:ToolResultMaxChars", errors);
        Positive(limits.ConfirmationTtlMinutes, "Limits:ConfirmationTtlMinutes", errors);
        Positive(limits.MaxArgumentBytes, "Limits:MaxArgumentBytes", errors);
        Positive(limits.MaxOutputTokens, "Limits:MaxOutputTokens", errors);
        Positive(limits.MaxHistoryMessages, "Limits:MaxHistoryMessages", errors);
        Positive(limits.MaxImagesPerTurn, "Limits:MaxImagesPerTurn", errors);
        Positive(limits.MaxImageBytes, "Limits:MaxImageBytes", errors);
        Positive(limits.WebSearchTimeoutSeconds, "Limits:WebSearchTimeoutSeconds", errors);
        Positive(limits.MaxWebSearchOutputTokens, "Limits:MaxWebSearchOutputTokens", errors);
        return errors;
    }

    public static IReadOnlyList<string> ValidateMcp(AiMcpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var errors = new List<string>();
        if (!options.Enabled)
        {
            return errors;
        }

        ValidateUrl(options, options.PublicBaseUrl, "PublicBaseUrl", errors);
        ValidateUrl(options, options.WebBaseUrl, "WebBaseUrl", errors);
        Positive(options.Limits.CallsPerMinutePerConnection, "Limits:CallsPerMinutePerConnection", errors);
        Positive(options.Limits.CallsPerMinutePerUser, "Limits:CallsPerMinutePerUser", errors);
        Positive(options.Limits.MaxResultBytes, "Limits:MaxResultBytes", errors);
        Positive(options.Limits.PageSize, "Limits:PageSize", errors);
        Positive(options.Limits.ToolPageSize, "Limits:ToolPageSize", errors);
        Positive(options.Limits.ToolMaxPageSize, "Limits:ToolMaxPageSize", errors);
        Positive(options.Limits.ToolResultMaxChars, "Limits:ToolResultMaxChars", errors);
        if (options.Limits.ToolPageSize > options.Limits.ToolMaxPageSize)
        {
            errors.Add("Ai:Mcp:Limits:ToolPageSize must not exceed Ai:Mcp:Limits:ToolMaxPageSize.");
        }

        if (options.Limits.ToolResultMaxChars >= options.Limits.MaxResultBytes)
        {
            errors.Add("Ai:Mcp:Limits:ToolResultMaxChars must be below Ai:Mcp:Limits:MaxResultBytes, which also counts the envelope.");
        }

        Positive(options.Limits.HttpPermitsPerMinutePerIp, "Limits:HttpPermitsPerMinutePerIp", errors);
        Positive(options.Limits.RegistrationPermitsPerMinutePerIp, "Limits:RegistrationPermitsPerMinutePerIp", errors);
        Positive(options.Tokens.AccessMinutes, "Tokens:AccessMinutes", errors);
        Positive(options.Tokens.RefreshDays, "Tokens:RefreshDays", errors);
        Positive(options.Tokens.ConnectionMaxDays, "Tokens:ConnectionMaxDays", errors);
        Positive(options.Tokens.CodeSeconds, "Tokens:CodeSeconds", errors);
        Positive(options.Registration.MaxRedirectUris, "Registration:MaxRedirectUris", errors);
        Positive(options.Registration.UnusedClientDays, "Registration:UnusedClientDays", errors);
        Positive(options.Registration.MaxUnusedClients, "Registration:MaxUnusedClients", errors);
        return errors;
    }

    public static IReadOnlyList<string> ValidateProviders(AiProvidersOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var errors = new List<string>();
        foreach (var (name, endpoint) in new[] { ("Anthropic", options.Anthropic), ("OpenAi", options.OpenAi), ("Gemini", options.Gemini) })
        {
            if (!Uri.TryCreate(endpoint.BaseUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                errors.Add($"Ai:Providers:{name}:BaseUrl must be an absolute HTTPS address.");
            }

            Positive(endpoint.TimeoutSeconds, $"Ai:Providers:{name}:TimeoutSeconds", errors);
        }

        return errors;
    }

    private static void ValidateUrl(AiMcpOptions options, string value, string key, List<string> errors)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
        {
            errors.Add($"Ai:Mcp:{key} must be an absolute URL when Ai:Mcp:Enabled is true.");
            return;
        }

        var secure = uri.Scheme == Uri.UriSchemeHttps;
        if (!secure && (options.RequireHttps || uri.Scheme != Uri.UriSchemeHttp))
        {
            errors.Add($"Ai:Mcp:{key} must use HTTPS.");
        }
    }

    private static void Positive(int value, string key, List<string> errors)
    {
        if (value <= 0)
        {
            errors.Add($"Ai:{key} must be strictly positive.");
        }
    }
}
