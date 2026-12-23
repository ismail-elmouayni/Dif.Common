# Dif.Common.Auth.Web

The session and the account screens of a Blazor web application that signs in on a `Dif.Common.Auth` server. The tokens stay in an encrypted HttpOnly cookie and in the server circuit; no script can read them.

## Registration

<!-- snippet:snippet-web-registration -->
```csharp
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddAuthWeb(builder.Configuration, options =>
{
    options.ClientId = SampleClients.Web;
    options.Texts.Culture = CultureInfo.GetCultureInfo("fr");
});
```

<!-- snippet:snippet-web-endpoints -->
```csharp
app.UseHttpsRedirection();
app.UseAuthWeb();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapAuthWeb();
app.MapRazorComponents<SampleApp>().AddInteractiveServerRenderMode();
```

`UseAuthWeb` sends no referrer from the password reset pages. `MapAuthWeb` maps `/Account/Login` and `/Account/Logout`. The host keeps its Data Protection keys: a cookie is readable only with the keys that wrote it.

An API client of the host uses the same session:

<!-- snippet:snippet-web-client -->
```csharp
builder.Services.AddScoped(provider => new SampleApiClient(provider.CreateAuthenticatedHttpClient()));
```

## Screens

The host writes one page per view, with its own address, render mode and layout.

| View | Page | Parameters from the address |
|---|---|---|
| `RegistrationView` | static or interactive | |
| `EmailConfirmationView` | static, `[StreamRendering]` | `UserId`, `Token` |
| `PasswordResetRequestView` | interactive | |
| `PasswordResetConfirmView` | interactive | `Email`, `Token` |

`RedirectToLogin` goes in the `NotAuthorized` content of the router; `NavigationManager.NavigateToSignIn()` does the same from code. `PasswordField` wraps any password input.

Every page needs `<script src="_content/Dif.Common.Auth.Web/password-visibility.js"></script>`. The views use the classes `form-field`, `form-hint`, `field-error`, `btn-primary`, `alert`, `alert-success`, `alert-info`, `alert-error` and `text-muted`. A host without them links `_content/Dif.Common.Auth.Web/auth.css`, whose `--auth-*` properties it can replace.

## Options

| Option | Default | Meaning |
|---|---|---|
| `Authority` | configuration `ApiBase` | Address of the authorization server and of the account routes |
| `ClientId` | none | Used when `Authentication:Web:ClientId` is not configured |
| `Scopes` | `openid profile email roles offline_access` | Scopes of the sign-in |
| `RegisterPath`, `PasswordResetPath` | `/register`, `/password-reset` | Addresses of the host pages |
| `Texts` | language of the request | Fixed language and texts of the host |
| `IconTemplate` | icons of the package | Draws an icon of the host by name (`AuthIcons`) |

| Configuration | Default |
|---|---|
| `ApiBase` | required when `Authority` is null |
| `Authentication:Web:ClientId`, `ClientSecret` | value of `ClientId`, none (public client) |
| `Recovery:SignInUrl` | `/Account/Login`; a local path or an absolute http(s) address, checked at start |

Known limit: after a click, `password-visibility.js` names the show and hide button in French, whatever the language of the screens.
