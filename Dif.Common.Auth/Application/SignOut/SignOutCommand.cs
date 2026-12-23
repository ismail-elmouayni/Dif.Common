namespace Dif.Common.Auth.Application.SignOut;

using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline.Behaviors.Authentication;

/// <summary>Revokes the caller's outstanding authorizations and tokens. Caller is taken from the context.</summary>
public sealed record SignOutCommand : ICommand, IRequireAuthentication
{
    public string CommandType => nameof(SignOutCommand);
}
