namespace Dif.Common.AiHarness.Application.Options;

/// <summary>
/// Configuration <c>Ai:Mcp</c>. Disabled by default, and it never holds a secret: signing and encryption keys come from the host configuration.
/// <see cref="PublicBaseUrl"/> is the address external clients reach; <see cref="WebBaseUrl"/> builds the links shown by the host.
/// </summary>
public sealed class AiMcpOptions
{
    public bool Enabled { get; set; }

    public string PublicBaseUrl { get; set; } = string.Empty;

    public string WebBaseUrl { get; set; } = string.Empty;

    /// <summary>The name of the external MCP server announced to clients (<c>serverInfo.name</c>).</summary>
    public string ServerName { get; set; } = "ai-harness";

    /// <summary>The audit action written when a member no longer holds the tenant of a connection (the host may keep its own name).</summary>
    public string TenantAccessLostAuditAction { get; set; } = "ai.mcp_tenant_access_lost";

    public bool RequireHttps { get; set; } = true;

    public List<string> AllowedOrigins { get; set; } = [];

    /// <summary>Path of the dynamic client registration endpoint, relative to <see cref="PublicBaseUrl"/>.</summary>
    public string RegistrationPath { get; set; } = "/connect/register";

    public McpLimitsOptions Limits { get; set; } = new();

    public McpTokenOptions Tokens { get; set; } = new();

    public McpRegistrationOptions Registration { get; set; } = new();

    public List<McpPreregisteredClientOptions> PreregisteredClients { get; set; } = [];

    /// <summary>Optional CSS of the consent page, and the brand name shown on it.</summary>
    public string? ConsentCssUrl { get; set; }

    public string? ConsentBrandName { get; set; }
}

/// <summary>Limits of tool calls and results.</summary>
public sealed class McpLimitsOptions
{
    public int CallsPerMinutePerConnection { get; set; } = 60;

    public int CallsPerMinutePerUser { get; set; } = 120;

    public int MaxResultBytes { get; set; } = 102_400;

    public int PageSize { get; set; } = 50;

    /// <summary>The page size of a list tool called without <c>pageSize</c>.</summary>
    public int ToolPageSize { get; set; } = 50;

    /// <summary>The largest <c>pageSize</c> a list tool accepts. It is the maximum shown in the tool schemas and the one checked on each call.</summary>
    public int ToolMaxPageSize { get; set; } = 50;

    /// <summary>The largest serialized tool result, in characters, before it is refused as too large. It must stay below <see cref="MaxResultBytes"/>.</summary>
    public int ToolResultMaxChars { get; set; } = 90_000;

    public int HttpPermitsPerMinutePerIp { get; set; } = 300;

    /// <summary>The per-IP budget of dynamic client registration, apart from the MCP endpoint's budget.</summary>
    public int RegistrationPermitsPerMinutePerIp { get; set; } = 10;
}

/// <summary>Lifetimes of the tokens and of the authorization code.</summary>
public sealed class McpTokenOptions
{
    public int AccessMinutes { get; set; } = 15;

    public int RefreshDays { get; set; } = 30;

    public int ConnectionMaxDays { get; set; } = 90;

    public int CodeSeconds { get; set; } = 60;
}

/// <summary>Dynamic client registration limits.</summary>
public sealed class McpRegistrationOptions
{
    public bool DynamicEnabled { get; set; } = true;

    public int MaxRedirectUris { get; set; } = 5;

    public int UnusedClientDays { get; set; } = 7;

    public int MaxUnusedClients { get; set; } = 200;
}

/// <summary>A client registered by configuration rather than dynamically. Its identifier and redirections are public, never a secret.</summary>
public sealed class McpPreregisteredClientOptions
{
    public string ClientId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public List<string> RedirectUris { get; set; } = [];
}
