namespace Dif.Common.AiHarness.Mcp;

/// <summary>
/// The host's wiring of the MCP authentication. The package never issues tokens: the host's identity system does (see the readme, the six-point contract).
/// </summary>
public sealed class AiMcpAuthOptions
{
    /// <summary>
    /// The authentication scheme of the host that validates access tokens (for example the OpenIddict validation scheme). The package's <c>Bearer</c>
    /// policy scheme forwards to it. Required when the external MCP server is enabled.
    /// </summary>
    public string TokenValidationScheme { get; set; } = string.Empty;

    /// <summary>
    /// The path prefixes the token isolation leaves alone: the host's authorization-server endpoints, which accept MCP tokens for the consent and the
    /// revocation. Defaults to the protocol paths of the host (<c>/connect</c>) and the discovery documents.
    /// </summary>
    public List<string> IsolationExemptPathPrefixes { get; set; } = ["/connect", "/.well-known"];
}
