using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Mcp.RegisterMcpClient;

/// <summary>Dynamic client registration (RFC 7591): the redirections are validated strictly and the name is cleaned before the client exists.</summary>
public sealed record RegisterMcpClientCommand(string DisplayName, IReadOnlyList<string> RedirectUris) : ICommand
{
    public string CommandType => nameof(RegisterMcpClientCommand);
}

public sealed record RegisteredMcpClient(string ClientId, string DisplayName, IReadOnlyList<string> RedirectUris);
