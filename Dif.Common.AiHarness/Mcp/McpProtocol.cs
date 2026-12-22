namespace Dif.Common.AiHarness.Mcp;

/// <summary>The protocol constants of the external MCP server, shared by the authorization server and the transport.</summary>
public static class McpProtocol
{
    /// <summary>The private claim that binds a token to its connection. Never accepted by the other endpoints.</summary>
    public const string ConnectionClaim = "mcp_conn";

    /// <summary>The path of the MCP endpoint, relative to the public base address.</summary>
    public const string Path = "/mcp";

    /// <summary>The protected resource of the external MCP server (RFC 8707): the audience of its tokens.</summary>
    public static string ResourceOf(string publicBaseUrl) => publicBaseUrl.TrimEnd('/') + Path;
}
