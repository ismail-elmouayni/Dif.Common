namespace Dif.Common.AiHarness.Domain.Enums;

/// <summary>
/// How an AI action was authorised: with the member's own API key, or through an external MCP client. Derived from the provider, never stored
/// on its own.
/// </summary>
public enum AiAccessMode
{
    ApiKey,
    Mcp,
}
