namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// Which channel may offer a capability. <see cref="Chat"/> capabilities are offered to the chat sessions and to the external channel;
/// <see cref="ExternalMcpOnly"/> ones only to an external MCP client, never to the chat. <see cref="Internal"/> capabilities are only evaluated by
/// the host's own use cases: they are never offered to a chat session nor to an external MCP client, and never executed through a tool session.
/// </summary>
public enum AiToolExposure
{
    Chat,
    ExternalMcpOnly,
    Internal,
}
