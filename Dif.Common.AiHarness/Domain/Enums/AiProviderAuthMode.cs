namespace Dif.Common.AiHarness.Domain.Enums;

/// <summary>How a provider is authenticated: with the user's own key, by the platform with no user key, or by an external MCP client.</summary>
public enum AiProviderAuthMode
{
    UserApiKey,
    PlatformManaged,

    /// <summary>The call comes from an external MCP client authorised by OAuth; no key and no platform engine is involved.</summary>
    ExternalClient,
}
