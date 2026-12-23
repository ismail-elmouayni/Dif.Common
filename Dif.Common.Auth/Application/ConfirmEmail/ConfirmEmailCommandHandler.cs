namespace Dif.Common.Auth.Application.ConfirmEmail;

using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

public sealed class ConfirmEmailCommandHandler(IAuthAccountService identity) : ICommandHandler<ConfirmEmailCommand>
{
    public Task<Result> HandleAsync(ConfirmEmailCommand command, CancellationToken cancellationToken) =>
        identity.ConfirmEmailAsync(command.UserId, command.Token, cancellationToken);
}
