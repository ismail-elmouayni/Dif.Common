using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Domain.Mcp;

/// <summary>
/// The only OAuth scopes an external MCP client can hold. Read is required; there is no administration scope, so no token can reach an
/// administration route whatever the scope check does.
/// </summary>
public static class AiMcpScopes
{
    public const string Read = "mcp:read";
    public const string Write = "mcp:write";

    /// <summary>Every known scope, in the canonical order used to store and show them.</summary>
    public static IReadOnlyList<string> All { get; } = [Read, Write];

    public static bool IsKnown(string scope) => All.Contains(scope, StringComparer.Ordinal);

    /// <summary>
    /// Whether granted scopes allow a call of this effect level. Read needs <c>mcp:read</c>; every write level needs <c>mcp:write</c>; Notify has
    /// no capability and is never allowed. The single rule shared by the connection and the MCP call identity.
    /// </summary>
    public static bool Allows(IEnumerable<string> granted, AiEffectLevel level)
    {
        var scopes = granted.ToList();
        return level switch
        {
            AiEffectLevel.Read => scopes.Contains(Read, StringComparer.Ordinal),
            AiEffectLevel.Notify => false,
            _ => scopes.Contains(Write, StringComparer.Ordinal),
        };
    }
}
