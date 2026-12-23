namespace Dif.Common.Auth.Application;

/// <summary>
/// Internal to the registration flow; never surfaced to the HTTP response. <see cref="Created"/> carries the
/// confirmation token so the handler can send it; <see cref="AlreadyRegistered"/> carries nothing and sends nothing.
/// </summary>
public abstract record IdentityRegistrationOutcome
{
    public sealed record Created(string UserId, string ConfirmationToken) : IdentityRegistrationOutcome;

    public sealed record AlreadyRegistered : IdentityRegistrationOutcome;
}
