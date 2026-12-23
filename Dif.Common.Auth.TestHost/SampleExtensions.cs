namespace Dif.Common.Auth.TestHost;

using Dif.Common.Auth.Api;
using OpenIddict.Server;

public static class SampleClients
{
    public const string Web = "sample-web";
}

public static class EmailTemplateIds
{
    public const string PasswordReset = "password-reset";
    public const string AccountCreation = "account-creation";
    public const string PasswordChanged = "password-changed";
}

public sealed record SampleCaller(bool IsAuthenticated, string? Subject, string? Email, string? AuthorizationId);

#region snippet-authorize-step
/// <summary>Takes over the requests that carry <c>sample_consent</c> and leaves the others to the standard sign-in.</summary>
public sealed class SampleConsentStep : IAuthorizeStep
{
    public const string Answer = "sample consent page";

    public Task<IResult?> TryHandleAsync(AuthorizeContext context) =>
        Task.FromResult(context.Request.GetParameter("sample_consent") is null ? null : Results.Text(Answer));
}
#endregion

/// <summary>A token check of the host. It keeps the subjects it saw, so a test proves it runs after the checks of the package.</summary>
public sealed class SampleTokenCheck : IOpenIddictServerHandler<OpenIddictServerEvents.HandleTokenRequestContext>
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _subjects = new();

    public IReadOnlyCollection<string> Subjects => _subjects;

    public ValueTask HandleAsync(OpenIddictServerEvents.HandleTokenRequestContext context)
    {
        _subjects.Enqueue(context.Principal?.FindFirst("sub")?.Value ?? string.Empty);
        return default;
    }
}
