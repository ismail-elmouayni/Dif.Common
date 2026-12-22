using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp.GrantMcpConnection;

public sealed class GrantMcpConnectionCommandHandler(IAiHostContext host, AiMcpConsentFlow flow) : ICommandHandler<GrantMcpConnectionCommand, GrantedMcpConnection>
{
    public async Task<Result<GrantedMcpConnection>> HandleAsync(GrantMcpConnectionCommand command, CancellationToken cancellationToken)
    {
        var current = await host.GetCurrentUserAsync(cancellationToken);
        if (current is null)
        {
            return Result.Fail<GrantedMcpConnection>(new Error("Sign in is required.").WithMetadata("ErrorType", "Unauthorized"));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var granted = await flow.GrantAsync(userId, current.IdentitySubject, command.TenantId, command.ClientId, command.Scopes, cancellationToken);
        return granted.IsFailed
            ? Result.Fail<GrantedMcpConnection>(granted.Errors)
            : Result.Ok(new GrantedMcpConnection(granted.Value));
    }
}
