# Dif.Common.Auth.Client

The HTTP side of `Dif.Common.Auth` for any .NET application. It has no ASP.NET Core and no UI dependency.

| Type | Role |
|---|---|
| `IAuthClient`, `AuthClient` | Registration, email confirmation, password reset and sign-out. A refusal is a result (`AuthResult`), a network failure an `HttpRequestException` |
| `OAuthTokenClient` | One refresh at `/connect/token`: `Refreshed`, `Refused` or `Unavailable` |
| `SharedRefresh` | One call per presented refresh token. New tokens are kept 30 minutes for late callers, a refusal 30 seconds, an outage not at all |
| `RefreshPolicy` | `AnyRefusal`: every answer without tokens ends the session (web). `InvalidGrantOnly`: only `invalid_grant` does (mobile) |

<!-- snippet:snippet-client-registration -->
```csharp
services.AddHttpClient<IAuthClient, AuthClient>(client => client.BaseAddress = server);
```

`Dif.Common.Auth.Web` registers these types itself.
