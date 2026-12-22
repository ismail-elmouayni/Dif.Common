using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Dif.Common.AiHarness.Testing.Contracts;

/// <summary>
/// The host-independent MCP contract: the protected resource metadata, the dynamic client registration rules and the challenge of an unauthenticated
/// MCP request. Any host that mounts the package's MCP endpoints (the TestHost, Compta.AI) derives from it and supplies an anonymous client and the
/// resource URI of its MCP endpoint.
/// </summary>
public abstract class AiMcpHostContractTests
{
    /// <summary>An HTTP client of the host, without any credential.</summary>
    protected abstract HttpClient CreateAnonymousClient();

    /// <summary>The absolute URI of the MCP resource (the audience of its tokens), for example <c>https://host/mcp</c>.</summary>
    protected abstract string McpResource { get; }

    /// <summary>The MCP endpoint path of the host, relative to its base address.</summary>
    protected virtual string McpPath => "/mcp";

    [Fact]
    public async Task ProtectedResourceMetadata_WhenRequested_ShouldDescribeTheResourceAndItsAuthorizationServer_AC4_1()
    {
        var response = await CreateAnonymousClient().GetAsync("/.well-known/oauth-protected-resource");
        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Equal(McpResource, json["resource"]?.GetValue<string>()),
            () => Assert.NotEmpty(json["authorization_servers"]!.AsArray()),
            () => Assert.NotEmpty(json["scopes_supported"]!.AsArray()));
    }

    [Fact]
    public async Task RegisterClient_WhenValid_ShouldReturn201WithAClientId_AC4_1()
    {
        var response = await CreateAnonymousClient().PostAsJsonAsync(
            "/connect/register",
            new { client_name = "Contract client", redirect_uris = new[] { "http://localhost/callback" } });
        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Created, response.StatusCode),
            () => Assert.False(string.IsNullOrWhiteSpace(json["client_id"]?.GetValue<string>())),
            () => Assert.Equal("none", json["token_endpoint_auth_method"]?.GetValue<string>()));
    }

    [Fact]
    public async Task RegisterClient_WhenRedirectUriIsNotAcceptable_ShouldRefuseWithInvalidClientMetadata_AC4_1()
    {
        var response = await CreateAnonymousClient().PostAsJsonAsync(
            "/connect/register",
            new { client_name = "Contract client", redirect_uris = new[] { "http://example.com/callback" } });
        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode),
            () => Assert.Equal("invalid_client_metadata", json["error"]?.GetValue<string>()));
    }

    [Fact]
    public async Task Mcp_WhenNoToken_ShouldChallengeWithTheResourceMetadata_AC4_1()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, McpPath)
        {
            Content = new StringContent("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");

        var response = await CreateAnonymousClient().SendAsync(request);

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode),
            () => Assert.Contains("resource_metadata", response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal));
    }
}
