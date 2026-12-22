using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>Built-in descriptors of the remote providers the package ships adapters for.</summary>
public static class AiBuiltInProviders
{
    public static AiProviderDescriptor Anthropic { get; } = new(AiProviderId.Anthropic, "Claude (Anthropic)", AiProviderAuthMode.UserApiKey);

    public static AiProviderDescriptor OpenAI { get; } = new(AiProviderId.OpenAI, "OpenAI (ChatGPT API)", AiProviderAuthMode.UserApiKey);

    public static AiProviderDescriptor Gemini { get; } = new(AiProviderId.Gemini, "Google Gemini", AiProviderAuthMode.UserApiKey);

    /// <summary>The pseudo-provider of external MCP clients: no key and no platform engine is involved.</summary>
    public static AiProviderDescriptor ExternalMcp { get; } = new(AiProviderId.ExternalMcp, "External AI client", AiProviderAuthMode.ExternalClient);
}
