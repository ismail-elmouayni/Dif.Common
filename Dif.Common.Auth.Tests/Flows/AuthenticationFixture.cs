namespace Dif.Common.Auth.Tests.Flows;

using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dif.Common.Auth.Domain;
using Dif.Common.Auth.Infrastructure;
using Dif.Common.Auth.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenIddict.Abstractions;

/// <summary>
/// Hosts the test application with the real ASP.NET Core Identity and OpenIddict pipeline (no test authentication scheme). Only the
/// outbound email is captured, so tests can read the confirmation token that would have been mailed. Each fixture has its own
/// in-memory database, and the rate limit is raised so the suite is not throttled by its own sign-ins.
/// </summary>
public sealed class AuthenticationFixture : WebApplicationFactory<Program>
{
    public const string Password = "Correct-Horse-42!";
    public const string RedirectUri = "https://localhost:5002/signin-oidc";

    private readonly string _databaseName = $"authentication-{Guid.NewGuid():N}";

    public CapturingEmailSender Emails => Services.GetRequiredService<CapturingEmailSender>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Authentication:RateLimit:PermitsPerMinute", "100000");
        builder.UseSetting("Authentication:PasswordReset:RequestPermitsPerMinute", "100000");
        builder.UseSetting("Authentication:PasswordReset:ConfirmPermitsPerMinute", "100000");
        // The baseline SMTP section supplies the public base URL used by every link; the catalog is private to this fixture.
        builder.UseSetting("Email:Host", "localhost");
        builder.UseSetting("Email:Port", "2525");
        builder.UseSetting("Email:SecureSocket", "None");
        builder.UseSetting("Email:FromAddress", "no-reply@example.test");
        builder.UseSetting("Email:PublicBaseUrl", "https://localhost:5103");
        builder.UseSetting("Emailing:TemplatesPath", Path.Combine(Path.GetTempPath(), "dif-auth-" + _databaseName, "email-templates.json"));
        builder.UseSetting("Sample:Database", _databaseName);
    }

    /// <summary>A browser-like client that keeps cookies and does not follow redirects, so each hop can be asserted.</summary>
    /// <remarks>HTTPS base address: OpenIddict only accepts HTTPS transport by default (production requirement).</remarks>
    public HttpClient CreateBrowser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = true,
        AllowAutoRedirect = false,
    });

    public static string AuthorizationUri() =>
        "/connect/authorize?" + string.Join('&',
            $"client_id={Uri.EscapeDataString(SampleClients.Web)}",
            $"redirect_uri={Uri.EscapeDataString(RedirectUri)}",
            "response_type=code",
            "scope=openid%20email%20roles%20offline_access",
            $"code_challenge={new string('A', 43)}",
            "code_challenge_method=S256",
            "state=test-state");

    public static string LogoutUri(string postLogoutRedirectUri) =>
        "/connect/logout?client_id=" + Uri.EscapeDataString(SampleClients.Web)
        + "&post_logout_redirect_uri=" + Uri.EscapeDataString(postLogoutRedirectUri);

    public async Task<OpenIddictApplicationDescriptor> ReseedWebClientWithoutLogoutAsync()
    {
        using var scope = Services.CreateScope();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var client = await applications.FindByClientIdAsync(SampleClients.Web)
            ?? throw new InvalidOperationException("The Web client was not seeded.");
        var descriptor = new OpenIddictApplicationDescriptor();
        await applications.PopulateAsync(descriptor, client);
        descriptor.PostLogoutRedirectUris.Clear();
        descriptor.Permissions.Remove(OpenIddictConstants.Permissions.Endpoints.EndSession);
        descriptor.Permissions.Remove(OpenIddictConstants.Permissions.Scopes.Profile);
        await applications.UpdateAsync(client, descriptor);
        var seeder = Services.GetServices<IHostedService>().OfType<AuthSeedingService>().Single();
        try
        {
            await seeder.StartAsync(CancellationToken.None);
            using var verificationScope = Services.CreateScope();
            var verification = verificationScope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var updated = await verification.FindByClientIdAsync(SampleClients.Web)
                ?? throw new InvalidOperationException("The Web client was not found after seeding.");
            var result = new OpenIddictApplicationDescriptor();
            await verification.PopulateAsync(result, updated);
            return result;
        }
        finally
        {
            await seeder.StartAsync(CancellationToken.None);
        }
    }

    /// <summary>Registers an account through the API and confirms its email with the captured token.</summary>
    public async Task<string> RegisterConfirmedAccountAsync(HttpClient client, string email, string? displayName = "Test Person")
    {
        var register = await client.PostAsJsonAsync("/auth/register", new { Email = email, Password, DisplayName = displayName });
        register.EnsureSuccessStatusCode();

        var confirmation = Emails.Confirmations.Last(message => message.To == email);
        var confirm = await client.PostAsJsonAsync("/auth/confirm-email", new { confirmation.UserId, confirmation.Token });
        confirm.EnsureSuccessStatusCode();
        return confirmation.UserId;
    }

    /// <summary>Runs the authorization-code + PKCE flow through the Api-hosted login page and returns the code and verifier.</summary>
    public static async Task<(string Code, string Verifier)> AuthorizeAsync(
        HttpClient browser, string email, string password = Password, bool profile = false)
    {
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var authorizeQuery = "/connect/authorize?" + string.Join('&',
            $"client_id={Uri.EscapeDataString(SampleClients.Web)}",
            $"redirect_uri={Uri.EscapeDataString(RedirectUri)}",
            "response_type=code",
            $"scope=openid%20email%20roles%20offline_access{(profile ? "%20profile" : string.Empty)}",
            $"code_challenge={challenge}",
            "code_challenge_method=S256",
            "state=test-state");

        // No Identity session yet: the authorize endpoint challenges the cookie and sends the browser to the login page.
        var toLogin = await browser.GetAsync(authorizeQuery);
        var loginPage = await browser.GetAsync(toLogin.Headers.Location);
        var html = await loginPage.Content.ReadAsStringAsync();
        var antiforgery = Regex.Match(html, "name=\"__RequestVerificationToken\" value=\"([^\"]+)\"").Groups[1].Value;
        var returnUrl = Regex.Match(html, "name=\"returnUrl\" value=\"([^\"]+)\"").Groups[1].Value;
        if (antiforgery.Length == 0)
        {
            throw new InvalidOperationException($"Login page status {(int)loginPage.StatusCode} (challenge {(int)toLogin.StatusCode} to {toLogin.Headers.Location}); challenge body {await toLogin.Content.ReadAsStringAsync()}");
        }
        var returnUrlDecoded = System.Net.WebUtility.HtmlDecode(returnUrl);

        var login = await browser.PostAsync("/Identity/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["email"] = email,
            ["password"] = password,
            ["returnUrl"] = returnUrlDecoded,
            ["__RequestVerificationToken"] = antiforgery,
        }));
        if (login.StatusCode != System.Net.HttpStatusCode.Redirect)
        {
            var body = await login.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Login did not redirect; status {(int)login.StatusCode}; token length {antiforgery.Length}; body {body[..Math.Min(300, body.Length)]}");
        }

        var authorized = await browser.GetAsync(login.Headers.Location);
        var callback = authorized.Headers.Location ?? throw new InvalidOperationException("Authorization did not redirect to the callback.");
        var code = System.Web.HttpUtility.ParseQueryString(callback.Query)["code"]
            ?? throw new InvalidOperationException("The callback carried no authorization code.");
        return (code, verifier);
    }

    public static async Task<HttpResponseMessage> ExchangeCodeAsync(HttpClient client, string code, string? verifier)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = SampleClients.Web,
        };
        if (verifier is not null)
        {
            form["code_verifier"] = verifier;
        }

        return await client.PostAsync("/connect/token", new FormUrlEncodedContent(form));
    }

    public static async Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken) =>
        await client.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = SampleClients.Web,
        }));

    /// <summary>Full sign-in: returns the token response (access and refresh tokens) for the given credentials.</summary>
    public async Task<TokenResponse> SignInAsync(string email, string password = Password)
    {
        var browser = CreateBrowser();
        var (code, verifier) = await AuthorizeAsync(browser, email, password);
        var token = await ExchangeCodeAsync(browser, code, verifier);
        token.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await token.Content.ReadAsStringAsync());
        return new TokenResponse(
            document.RootElement.GetProperty("access_token").GetString()!,
            document.RootElement.GetProperty("refresh_token").GetString()!);
    }

    public async Task UpdateUserAsync(string email, Func<AuthUser, UserManager<AuthUser>, Task> change)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AuthUser>>();
        var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("No such test user.");
        await change(user, users);
        var updated = await users.UpdateAsync(user);
        Assert.True(updated.Succeeded);
    }

    /// <summary>Decodes the (unencrypted, signed) JWT payload. Signature validity is proven separately by the API accepting it.</summary>
    public static JsonElement ReadPayload(string jwt)
    {
        var segment = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        segment += new string('=', (4 - (segment.Length % 4)) % 4);
        using var document = JsonDocument.Parse(Convert.FromBase64String(segment));
        return document.RootElement.Clone();
    }

    public static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public sealed record TokenResponse(string AccessToken, string RefreshToken);
}

[CollectionDefinition(Name)]
public sealed class AuthenticationCollection : ICollectionFixture<AuthenticationFixture>
{
    public const string Name = "authentication";
}
