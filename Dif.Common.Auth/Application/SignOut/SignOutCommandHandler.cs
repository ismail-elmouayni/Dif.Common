namespace Dif.Common.Auth.Application.SignOut;

using Dif.Common.ResultExtensions;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

public sealed class SignOutCommandHandler(IAuthCaller caller, IAuthAccountService identity)
    : ICommandHandler<SignOutCommand>
{
    public Task<Result> HandleAsync(SignOutCommand command, CancellationToken cancellationToken)
    {
        var subject = caller.Subject;
        if (!caller.IsAuthenticated || string.IsNullOrWhiteSpace(subject))
        {
            return Task.FromResult(ResultExtensions.Failure(AuthErrors.Unauthorized()));
        }

        return identity.SignOutAsync(subject, cancellationToken);
    }
}
