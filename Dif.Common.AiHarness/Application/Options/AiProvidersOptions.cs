namespace Dif.Common.AiHarness.Application.Options;

/// <summary>Endpoints of the built-in remote providers (<c>Ai:Providers</c>).</summary>
public sealed class AiProvidersOptions
{
    public const string SectionName = "Ai:Providers";

    public AiProviderEndpointOptions Anthropic { get; set; } = new() { BaseUrl = "https://api.anthropic.com" };

    public AiProviderEndpointOptions OpenAi { get; set; } = new() { BaseUrl = "https://api.openai.com" };

    public AiProviderEndpointOptions Gemini { get; set; } = new() { BaseUrl = "https://generativelanguage.googleapis.com" };
}

/// <summary>The base address and the timeout of one provider endpoint.</summary>
public sealed class AiProviderEndpointOptions
{
    public string BaseUrl { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 65;
}
