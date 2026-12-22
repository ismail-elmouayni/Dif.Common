using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp.RegisterMcpClient;

/// <summary>Registers a public client. Unused clients are capped globally, fresh ones included, so that the public endpoint cannot fill the store.</summary>
public sealed class RegisterMcpClientCommandHandler(
    IAiMcpAuthorizationServer server,
    AiMcpOptions options) : ICommandHandler<RegisterMcpClientCommand, RegisteredMcpClient>
{
    public async Task<Result<RegisteredMcpClient>> HandleAsync(RegisterMcpClientCommand command, CancellationToken cancellationToken)
    {
        if (!options.Registration.DynamicEnabled)
        {
            return Result.Fail<RegisteredMcpClient>(new ResultError("Dynamic client registration is disabled."));
        }

        var uris = McpRedirectUriRules.Validate(command.RedirectUris, options.Registration.MaxRedirectUris);
        if (uris.IsFailed)
        {
            return Result.Fail<RegisteredMcpClient>(uris.Errors);
        }

        var unused = await server.CountUnusedClientsAsync(options.Registration.MaxUnusedClients, cancellationToken);
        if (unused >= options.Registration.MaxUnusedClients)
        {
            return Result.Fail<RegisteredMcpClient>(new ConflictError("Too many registered clients without a connection. Try again later.", resourceId: null));
        }

        var name = McpRedirectUriRules.CleanName(command.DisplayName);
        var clientId = await server.RegisterClientAsync(new AiMcpClientRegistration(name, uris.Value), cancellationToken);
        return Result.Ok(new RegisteredMcpClient(clientId, name, uris.Value));
    }
}
