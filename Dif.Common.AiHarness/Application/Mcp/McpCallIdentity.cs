namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>
/// The identity of one external MCP call, read from the verified token and the connection (never from a tool argument). The host establishes it once
/// per request and it is read-only afterwards.
/// </summary>
public sealed class McpCallIdentity
{
    private bool _established;
    private List<string> _scopes = [];

    public Guid UserId { get; private set; }

    public string IdentitySubject { get; private set; } = string.Empty;

    public Guid TenantId { get; private set; }

    public Guid ConnectionId { get; private set; }

    /// <summary>The client name the external client declared. It is not verified.</summary>
    public string ClientName { get; private set; } = string.Empty;

    public IReadOnlyList<string> Scopes => _scopes;

    public bool IsEstablished => _established;

    public void Establish(Guid userId, string identitySubject, Guid tenantId, Guid connectionId, string clientName, IEnumerable<string> scopes)
    {
        if (_established)
        {
            throw new InvalidOperationException("The identity of this MCP call is already established.");
        }

        UserId = userId;
        IdentitySubject = identitySubject;
        TenantId = tenantId;
        ConnectionId = connectionId;
        ClientName = clientName;
        _scopes = scopes.ToList();
        _established = true;
    }

    /// <summary>Fails when no identity was established: no external call runs without the token's identity.</summary>
    public void EnsureEstablished()
    {
        if (!_established)
        {
            throw new InvalidOperationException("No MCP call identity is established for this request.");
        }
    }
}
