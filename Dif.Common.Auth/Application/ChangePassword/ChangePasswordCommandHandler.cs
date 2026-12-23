namespace Dif.Common.Auth.Application.ChangePassword;

using Dif.Common.ResultExtensions;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

public sealed class ChangePasswordCommandHandler(IAuthCaller caller, IAuthAccountService identity)
    : ICommandHandler<ChangePasswordCommand>
{
    public Task<Result> HandleAsync(ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var subject = caller.Subject;
        if (!caller.IsAuthenticated || string.IsNullOrWhiteSpace(subject))
        {
            return Task.FromResult(ResultExtensions.Failure(AuthErrors.Unauthorized()));
        }

        return identity.ChangePasswordAsync(subject, command.CurrentPassword, command.NewPassword, cancellationToken);
    }
}
