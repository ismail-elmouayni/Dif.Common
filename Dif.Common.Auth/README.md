# Dif.Common.Auth

Accounts (registration, confirmation, password reset and change), a sign-in page and an OAuth/OpenID Connect authorization server, over ASP.NET Core Identity and OpenIddict.

| Package | Content |
|---|---|
| `Dif.Common.Auth.Contracts` | Requests, responses and texts (French and English) |
| `Dif.Common.Auth` | Use cases, authorization server, routes and sign-in page |
| `Dif.Common.Auth.EntityFrameworkCore` | Storage in the EF Core context of the host |
| `Dif.Common.Auth.Client` | HTTP client of the account routes and token refresh, without ASP.NET Core |
| `Dif.Common.Auth.Web` | Session and account screens of a Blazor web application |

## Registration

<!-- snippet:snippet-pipeline -->
```csharp
builder.Services.AddMediatorPipeline(typeof(Program).Assembly);
builder.Services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthenticationBehavior<,>));
```

<!-- snippet:snippet-registration -->
```csharp
builder.Services.AddAntiforgery();
builder.Services
    .AddAuthServer(builder.Configuration, options =>
    {
        options.ProductName = "Sample App";
        options.Texts.Culture = CultureInfo.GetCultureInfo("fr");
        options.Roles.Add("operator");
        options.Clients.AddWeb(builder.Configuration, SampleClients.Web);
        options.Scopes.Add("sample:read");
        options.Resources.Add("https://resource.example.test/");
        options.Keys.UseTemporary(); // In production: options.Keys.Use(signingCertificate, encryptionCertificate).
        options.ConfigureServer(server => server.AddEventHandler<OpenIddictServerEvents.HandleTokenRequestContext>(
            handler => handler.UseSingletonHandler<SampleTokenCheck>()));
    })
    .AddEntityFrameworkStores<SampleContext>();
builder.Services.AddScoped<IAuthorizeStep, SampleConsentStep>();
builder.Services.AddAuthRateLimiter(builder.Configuration);
builder.Services.AddAuthorization();
```

The host also registers `AddEmailing` (package `Dif.Common.Emailing`), which sends the account messages. Register the migration of the database before `AddAuthServer`: roles and clients are written at start.

<!-- snippet:snippet-endpoints -->
```csharp
app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapAuthServer();
```

<!-- snippet:snippet-context -->
```csharp
public sealed class SampleContext(DbContextOptions<SampleContext> options) : IdentityDbContext<AuthUser, IdentityRole<Guid>, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.UseOpenIddict();
    }
}
```

## Options

| Option | Default | Meaning |
|---|---|---|
| `ProductName` | none, required | Name on the sign-in page |
| `Keys` | none, required | `Use(signing, encryption)` for persistent keys, `UseTemporary()` when tokens may end at each restart |
| `AccountPolicy` | any authenticated user | Policy of `/auth/change-password` and `/auth/sign-out` |
| `Roles`, `Clients`, `Scopes`, `Resources` | empty | What the server creates and advertises |
| `Emails` | see `AuthEmailOptions` | Template identifiers and the pages the links open |
| `Page` | neutral | Styles, logo, icon, theme key and sentence of the sign-in page |
| `Texts` | language of the request | Fixed language and texts of the host |
| `ConfigureServer` | none | Discovery metadata and token checks of the host; they run after the checks of the package |

## Configuration

| Key | Default |
|---|---|
| `Identity` (password, lockout) | ASP.NET Core defaults; a confirmed address is always required |
| `Authentication:Tokens:AccessTokenMinutes`, `RefreshTokenDays` | 15, 14 |
| `Authentication:PasswordReset:TokenLifetimeMinutes` | 60 (5 to 1440) |
| `Authentication:PasswordReset:RequestsPerAddressPerHour` | 3 |
| `Authentication:PasswordReset:RequestPermitsPerMinute`, `ConfirmPermitsPerMinute` | 5, 10 |
| `Authentication:RateLimit:PermitsPerMinute` | 20 |
| `Authentication:Clients:Web:ClientId`, `RedirectUri`, `ClientSecret` | value given to `AddWeb`, `https://localhost:5002/signin-oidc`, none (public client) |

## Rate limits

ASP.NET Core accepts one global limiter. A host that has its own calls `AuthRateLimits.TryGetRecoveryPartition` first and `TryGetSharedPartition` after its own rules, instead of `AddAuthRateLimiter`, which refuses to replace an existing limiter.

## A step in the authorization request

<!-- snippet:snippet-authorize-step -->
```csharp
/// <summary>Takes over the requests that carry <c>sample_consent</c> and leaves the others to the standard sign-in.</summary>
public sealed class SampleConsentStep : IAuthorizeStep
{
    public const string Answer = "sample consent page";

    public Task<IResult?> TryHandleAsync(AuthorizeContext context) =>
        Task.FromResult(context.Request.GetParameter("sample_consent") is null ? null : Results.Text(Answer));
}
```
