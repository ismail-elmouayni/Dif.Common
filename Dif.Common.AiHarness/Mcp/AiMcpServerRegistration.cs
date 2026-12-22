using Dif.Common.AiHarness.Api;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Domain.Mcp;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>The MCP authentication and server wiring of the host (<c>AddAiMcpAuth</c>), and the endpoint mapping of the external MCP server.</summary>
public static class AiMcpAuthRegistration
{
    /// <summary>The policy of the MCP endpoint: a valid token, for this resource, with the read scope and a connection claim.</summary>
    public const string McpAccessPolicy = "McpAccess";

    /// <summary>The scheme the SDK authenticates with (fixed by the SDK's contract).</summary>
    public const string BearerScheme = "Bearer";

    /// <summary>
    /// Registers the external MCP server when <c>Ai:Mcp:Enabled</c> is true: the <c>Bearer</c> policy scheme forwarding to the host's token validation,
    /// the SDK challenge carrying the protected resource metadata, the <c>McpAccess</c> policy, and the MCP server with its handlers. Nothing is
    /// registered while disabled, so the endpoint does not exist.
    /// </summary>
    public static IServiceCollection AddAiMcpAuth(this IServiceCollection services, IConfiguration configuration, Action<AiMcpAuthOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(configure);
        var mcp = RegisteredMcpOptions(services) ?? configuration.GetSection("Ai:Mcp").Get<AiMcpOptions>() ?? new AiMcpOptions();
        var auth = new AiMcpAuthOptions();
        configure(auth);
        // The options are registered even when the server is disabled: the token isolation of the host routes reads them (UseAiMcpSecurity).
        services.AddSingleton(auth);
        if (!mcp.Enabled)
        {
            return services;
        }

        if (string.IsNullOrWhiteSpace(auth.TokenValidationScheme))
        {
            throw new InvalidOperationException("AddAiMcpAuth requires TokenValidationScheme: the host scheme that validates MCP access tokens.");
        }

        var baseUrl = mcp.PublicBaseUrl.TrimEnd('/');
        var resource = McpProtocol.ResourceOf(baseUrl);
        // Bearer is the default authenticate and sign-in scheme (it validates through the host scheme); the challenge of an unauthenticated MCP request is
        // the SDK's, so that it carries resource_metadata.
        services.AddAuthentication(options =>
            {
                options.DefaultScheme = BearerScheme;
                options.DefaultAuthenticateScheme = BearerScheme;
                options.DefaultChallengeScheme = McpAuthenticationDefaults.AuthenticationScheme;
            })
            .AddPolicyScheme(BearerScheme, BearerScheme, options => options.ForwardDefault = auth.TokenValidationScheme)
            .AddMcp(options =>
            {
                options.ResourceMetadataUri = new Uri(baseUrl + AiMcpEndpoints.ProtectedResourceMetadataPath);
                options.ResourceMetadata = new ProtectedResourceMetadata
                {
                    Resource = resource,
                    AuthorizationServers = [baseUrl],
                    ScopesSupported = AiMcpScopes.All.ToList(),
                };
            });
        services.AddAuthorizationBuilder()
            .AddPolicy(McpAccessPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context => context.User.HasClaim(claim => claim.Type == McpProtocol.ConnectionClaim)
                    && context.User.HasAudience(resource)
                    && context.User.HasScope(AiMcpScopes.Read)));
        services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = mcp.ServerName, Version = "1.0.0" };
                options.Handlers = new McpServerHandlers
                {
                    ListToolsHandler = ExternalMcpHandlers.ListToolsAsync,
                    CallToolHandler = ExternalMcpHandlers.CallToolAsync,
                };
            })
            .WithHttpTransport(options => options.Stateless = true);
        return services;
    }

    /// <summary>
    /// The MCP options <c>AddAiHarness</c> registered (configuration bound, then the code options on top). Null when <c>AddAiHarness</c> has not been
    /// called before: then only the <c>Ai:Mcp</c> section is read.
    /// </summary>
    private static AiMcpOptions? RegisteredMcpOptions(IServiceCollection services) =>
        services.LastOrDefault(descriptor => descriptor.ServiceType == typeof(AiMcpOptions))?.ImplementationInstance as AiMcpOptions;
}
