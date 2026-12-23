namespace Dif.Common.Auth.Front.Tests.Support;

using System.Globalization;
using System.Net;
using Bunit;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Contracts.Texts;
using Dif.Common.Auth.Web;
using Dif.Common.Auth.Web.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

/// <summary>Renders the account views in French, as a host that fixes the language, over a double of the account routes.</summary>
public abstract class AccountViewContext : TestContext
{
    private static readonly IReadOnlyDictionary<string, string[]> _noFieldErrors = new Dictionary<string, string[]>();

    protected AccountViewContext()
    {
        Options.Texts.Culture = CultureInfo.GetCultureInfo("fr");
        Services.AddSingleton(Api.Object);
        Services.AddSingleton(Options);
        Services.AddSingleton<IAuthTexts>(new AuthTexts(Options.Texts));
        UseSignInUrl(AuthWebDefaults.LoginPath);
    }

    protected Mock<IAuthClient> Api { get; } = new();

    protected AuthWebOptions Options { get; } = new();

    protected void UseSignInUrl(string signInUrl) =>
        Services.AddSingleton<IOptions<RecoveryOptions>>(Microsoft.Extensions.Options.Options.Create(new RecoveryOptions { SignInUrl = signInUrl }));

    protected static AuthResult<T> Ok<T>(T value) => new(HttpStatusCode.OK, value, null, _noFieldErrors);

    protected static AuthResult NoContent() => new(HttpStatusCode.NoContent, null, _noFieldErrors);

    protected static AuthResult Failure(HttpStatusCode status) => new(status, null, _noFieldErrors);

    protected static AuthResult<T> Failure<T>(HttpStatusCode status) => new(status, default, null, _noFieldErrors);

    protected static AuthResult FieldFailure(string field, string message) =>
        new(HttpStatusCode.BadRequest, null, new Dictionary<string, string[]> { [field] = [message] });

    protected static AuthResult<T> FieldFailure<T>(string field, string message) =>
        new(HttpStatusCode.BadRequest, default, null, new Dictionary<string, string[]> { [field] = [message] });
}
