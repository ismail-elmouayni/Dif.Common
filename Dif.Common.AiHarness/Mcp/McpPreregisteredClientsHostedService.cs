using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>
/// Seeds the clients registered by configuration (<c>Ai:Mcp:PreregisteredClients</c>) at start, when the external server is enabled. Public clients only,
/// with no secret: the configuration holds the identifier, the name and the redirections. The host's authorization server decides what "exists" means:
/// <see cref="IAiMcpAuthorizationServer.EnsurePreregisteredClientAsync"/> changes nothing for a known identifier.
/// </summary>
public sealed class McpPreregisteredClientsHostedService(IServiceScopeFactory scopeFactory, AiMcpOptions options) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.Enabled || options.PreregisteredClients.Count == 0)
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAiMcpAuthorizationServer>();
        foreach (var client in options.PreregisteredClients.Where(client => !string.IsNullOrWhiteSpace(client.ClientId)))
        {
            await authorization.EnsurePreregisteredClientAsync(
                client.ClientId,
                new AiMcpClientRegistration(client.DisplayName, client.RedirectUris),
                cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
