# Dif.Common.AiHarness

The AI harness is a reusable package for .NET 8 applications. It provides API-key providers (Anthropic, OpenAI, Gemini, and a local engine), a chat engine with a tool-call loop, a capability registry and executor shared by chat and MCP, actions that need a human confirmation, a per-tenant policy, an external MCP server, and screens for Blazor.

The package has no dependency on any product. The host supplies identity, tenants, storage, protection and screen pages through the ports described below. The snippets in this readme are copied from `Dif.Common.AiHarness.TestHost/Program.cs` and are checked by `ReadmeSnippetTests`.

## Projects

| Project | Purpose |
|---|---|
| `Dif.Common.AiHarness.Contracts` | Wire DTOs and enums (no logic). |
| `Dif.Common.AiHarness` | Domain, application, providers, local engine, MCP server and endpoints. |
| `Dif.Common.AiHarness.Client` | `IAiHarnessClient` over HTTP and the shared view models. |
| `Dif.Common.AiHarness.Web` | Razor class library with the screens and `aih.css`. |
| `Dif.Common.AiHarness.Testing` | In-memory stores, host fakes and storage contract test bases. |
| `Dif.Common.AiHarness.TestHost` | Minimal host used by the tests and quoted by this readme. |

The package targets `net8.0`, builds with warnings as errors, and uses `Dif.Common.UseCaseHandling` and `Dif.Common.ResultExtensions`.

## Registration

Register the mediator, the harness and its configuration, then map the endpoints. The configuration keys are read from the `Ai` section, so the harness can be configured in `appsettings.json` or in code.

<!-- snippet:snippet-configuration -->
```csharp
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Ai:Mcp:Enabled"] = "true",
    ["Ai:Mcp:PublicBaseUrl"] = "http://localhost",
    ["Ai:Mcp:WebBaseUrl"] = "http://localhost",
    ["Ai:Mcp:RequireHttps"] = "false",
});
```
<!-- endsnippet -->

`AddMediatorPipeline` registers the host handlers. `AddAiHarness(configuration, options)` registers the harness; the `options` lambda declares providers, capabilities, policy rules, prompt, routes and the simulated provider.

<!-- snippet:snippet-registration -->
```csharp
builder.Services.AddMediatorPipeline(typeof(Program).Assembly);
builder.Services.AddAiHarness(builder.Configuration, options =>
{
    options.UseSimulatedProviders = true;
    options.Providers.AddAnthropic().AddOpenAi().AddGemini();
    options.Capabilities.Add(DummyCapabilities.ListItems);
    options.Capabilities.Add(DummyCapabilities.RenameItem);
    options.Capabilities.Add(DummyCapabilities.ExportItems);
    options.Capabilities.Add(DummyCapabilities.ListUnavailable);
});
```
<!-- endsnippet -->

Order of the sources. `AddAiHarness` binds the `Ai:*` configuration sections first, then runs the `options` lambda, so a value set in code wins over the same key in configuration. The option groups (`options.Limits`, `options.Mcp`, `options.Models`, `options.Onboarding`, `options.Local`, `options.ProviderEndpoints`) are read-only: set their members, do not replace them.

Order of the registrations. Host ports (storage, identity, tenant, reviewer, MCP authorization server, MCP token guard, change scrubber) may be registered before or after `AddAiHarness`, with `AddScoped` or `AddSingleton`. The package defaults are inserted at the front of the registrations, so the host registration always wins and no order is required. Do not register a host port with `TryAdd*`: the default already exists, so the host's implementation would be ignored.

`AddAiHarness` adds a startup check. It fails at start when a mandatory host port is missing or an option is invalid, and it lists the problems.

`AddAiMcpAuth` reads the MCP options that `AddAiHarness` resolved (the configuration with the code on top), so call `AddAiHarness` before `AddAiMcpAuth`. Without an earlier `AddAiHarness`, only the `Ai:Mcp` section is read.

`MapAiHarness` maps every route. `UseAiMcpSecurity` runs after `UseAuthentication` and before `UseAuthorization`: it adds the MCP request identity and the token isolation for the other routes, and does nothing when `Ai:Mcp:Enabled` is false.

<!-- snippet:snippet-map -->
```csharp
app.UseAuthentication();
app.UseAiMcpSecurity(enabled: true);
app.UseAuthorization();
app.MapAiHarness();
app.UseAntiforgery();
app.MapRazorComponents<App>();
```
<!-- endsnippet -->

Configuration keys read by the harness: `Ai:Mcp` (external MCP server), `Ai:Limits` (tool calls, timeouts), `Ai:Local` (local engine), `Ai:Models` (model catalog), `Ai:Onboarding` (provider onboarding), `Ai:Providers` (provider endpoints) and `Ai:Provider:UseFake` (simulated provider). The options lambda declares the host's providers, capabilities, rules and routes; the configuration keys hold the runtime settings.

## Declaring a capability

A capability is a tool the assistant can call. The host declares each one explicitly in `options.Capabilities`; nothing is discovered by reflection. In the test host, `Catalog` is the capability family, and the family is an open value (`AiCapabilityFamily`), not a fixed list.

<!-- snippet:snippet-capability -->
```csharp
public static AiCapability ListItems { get; } = new(
    ListItemsName,
    "Lists the items of the current tenant.",
    AiSchema.ForObject(AiSchemaField.Text("label", "Label")),
    Catalog,
    AiEffectLevel.Read,
    AiRequiredRight.Read,
    call => Task.FromResult(Result.Ok<object>(new { tenantId = call.TenantId, items = new[] { ListedLabel, "beta" } })));
```
<!-- endsnippet -->

Rules for a capability:

- The execute function receives an `AiCapabilityCall`. The tenant and the user come from the call (the host context), never from an argument. An argument named `tenantId` is ignored.
- `AiEffectLevel` is `Read`, `Notify`, `Propose`, `Prepare`, `Validate` or `Transmit`. `Validate` and `Transmit` change data or send it out, so they need a snapshot function and a verify function.
- The registry is built once at startup and validated: unique names, valid schemas, and snapshot and verify functions for `Validate` and `Transmit`.
- `AiRequiredRight` (`Read` or `Write`) is checked on every call against the rights of the caller on the tenant.

### Showing images to the model

A `Read` capability that has to show images returns an `AiToolContent`: the usual result object, and the images.

```csharp
call => Task.FromResult(Result.Ok<object>(new AiToolContent(new { itemId }, [AiImage.TryCreate(bytes)!])))
```

- `AiImage.TryCreate` reads the media type from the bytes and returns null when they are not a JPEG, PNG, GIF or WebP image. The host fetches the bytes, and checks the address before it opens it.
- `Ai:Limits:MaxImagesPerTurn` (5) bounds the images of a turn, all calls together, and `Ai:Limits:MaxImageBytes` (3 500 000) the size of each one.
- The images are visible during the turn of the call only. They are never stored or replayed: a later turn sees the result without them, with a notice that asks for a new call.
- The Anthropic, OpenAI and Gemini adapters send them. A host adapter opts in with `SupportsToolImages` and reads `AiToolResultPart.Images`. With an adapter or a model that cannot read images, the turn goes on without them and the model is told so.
- External MCP clients receive them as image content blocks.

### Searching the web

`AiWebSearchCapability.Create` builds a `Read` capability by which the assistant searches the web with the user's own provider and key. The host registers it with its names, its family and an optional country, and the tenant policy governs it like any other family.

```csharp
options.Capabilities.Add(AiWebSearchCapability.Create("search_web", "Searches the web when the user asks for it", "The question", new AiCapabilityFamily("Web"), "FR"));
```

- One search per user message, whatever its outcome. It is not an option. The provider call is limited to one search too (`max_uses` with Anthropic, `max_tool_calls` with OpenAI).
- The search is a separate call that carries the question alone (200 characters at most). A question with an e-mail address or a phone number is refused before it leaves.
- An answer that cites no page is reported as « nothing found »: its text never reaches the model.
- `AiMessageResponse.Sources` holds the pages of a stored search. Providers require them to be shown: use `AiSourceList` with the answer of the turn.
- Anthropic and OpenAI support it, Gemini does not. A host adapter opts in with `SupportsWebSearch` and `SearchWebAsync`. Without it, with an external MCP client, or when the policy asks for a confirmation, the capability is neither listed nor run.
- `Ai:Limits:WebSearchTimeoutSeconds` (35) and `Ai:Limits:MaxWebSearchOutputTokens` (4 096) bound the call. Its tokens count in the monthly budget; the price per search of the provider does not.

## Storage

The package defines six storage ports. The host implements them, usually with its own database, and registers each one with the scope the store needs. `IUnitOfWork` from `Dif.Common.UseCaseHandling` is also required.

| Port | Holds |
|---|---|
| `IAiConnectionStore` | Provider connections per user: ciphertext, hint, state, model cache, active flag. |
| `IAiConversationStore` | Conversations and messages per user and tenant. |
| `IAiActionStore` | Action records: state, idempotency key, target hash, review JSON, target reference. |
| `IAiPolicyStore` | The tenant AI policy and its rules. |
| `IAiMcpConnectionStore` | MCP connections: grant, revocation reason, expiry, scopes. |
| `IAiAuditStore` | The audit trail of every outcome. |

`IAiChangeScrubber` is a companion port that removes sensitive values from change traces. The package provides a no-op default.

Each store has a contract test base in `Dif.Common.AiHarness.Testing.Contracts`: `AiConnectionStoreContract`, `AiConversationStoreContract`, `AiActionStoreContract`, `AiPolicyStoreContract`, `AiMcpConnectionStoreContract` and `AiAuditStoreContract`. A host test class derives from the base and implements `CreateStore()` for its store. The in-memory implementations in `Dif.Common.AiHarness.Testing.Stores` are the reference. Connection stores must keep the key ciphertext as received and never encrypt or decrypt it themselves.

## Host identity and tenant

The harness never authenticates users itself. The host provides these ports:

| Port | Purpose |
|---|---|
| `IAiHostContext` | The current user (`GetCurrentUserAsync`), the user id (`ResolveUserIdAsync`), the established tenant (`TenantId`), `EstablishTenantAsync` and the caller's rights (`GetRightsAsync`). |
| `IAiMembership` | `FindActiveMemberRightsAsync(subject, tenantId)`. Used where no HTTP context exists (MCP, token guard, consent). A disabled account is not an active member. |
| `IAiTenantDirectory` | `ListAccessibleTenantsAsync(subject)` and `FindTenantNameAsync(tenantId)`, for the consent choice and the connection lists. |
| `IAiScreenUrls` | URLs of the host pages: confirmation page, tenant policy page, tenant members page and the account assistant page. |
| `IAiReviewer` (optional) | Produces a review report for an action and a fingerprint to re-check it at decision time. |

Until the host registers `IAiMembership`, `IAiTenantDirectory`, `IAiReviewer` and `IAiMcpAuthorizationServer`, the package uses `Unavailable*` defaults that fail closed: no member, no tenant, no client and no grant. `IAiMcpTokenGuard` defaults to the package guard, which checks the connection store and `IAiMembership`.

The identity is an ASP.NET Core authentication scheme. The test host registers a bearer scheme and gives its name to the MCP server (see OAuth and MCP). The subject claim is `sub` (`AiMcpClaims.Subject`).

<!-- snippet:snippet-host-ports -->
```csharp
builder.Services.AddTestHostPorts();
```
<!-- endsnippet -->

`AddTestHostPorts` is the test host's extension method that registers the in-memory stores, the host fakes and a `TestHostContext`. A real host registers its own implementations of the same ports.

<!-- snippet:snippet-identity -->
```csharp
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, TestBearerHandler>(TestBearer.Scheme, _ => { });
builder.Services.AddAiMcpAuth(builder.Configuration, auth => auth.TokenValidationScheme = TestBearer.Scheme);
```
<!-- endsnippet -->

## Protection

API keys are protected through `IAiSecretProtector`:

- `Protect(plaintext)` returns the ciphertext stored in the connection. `Unprotect(ciphertext)` returns the plaintext when a provider call needs it.
- The purpose is fixed by the package (`AiSecretPurposes.ApiKey`, `Dif.Common.AiHarness.ApiKey`). The host implementation binds it as associated data, for example with ASP.NET Core Data Protection.
- When the ciphertext can no longer be read (rotated or foreign key), `Unprotect` throws `AiSecretUnreadableException`. The harness then asks the user to enter the key again.
- A key is never returned by an endpoint, never logged and never written to the audit trail. Only a hint (the last characters) is shown.

## OAuth and MCP

The external MCP server lets an MCP client act for a user on a tenant, through the same executor as the chat. The identity provider of the host issues the tokens. The package provides the resource side with `AddAiMcpAuth`, which registers the `Bearer` policy scheme that forwards to the host token scheme, the MCP challenge with its protected resource metadata, the `McpAccess` policy and the MCP server. The package does not depend on OpenIddict or ASP.NET Core Identity.

The host must provide six points. The package tests prove the package side only; the host proves the rest (PKCE, discovery, refresh) with its own identity tests.

1. **Authorization server port.** Implement `IAiMcpAuthorizationServer`: register and find clients, create and revoke authorizations, count and delete unused clients, and ensure pre-registered clients. An MCP client is a public client with an explicit consent, an authorization code with PKCE and refresh tokens, and the scopes `mcp:read` and `mcp:write`.
2. **Token claims.** The access token carries `sub` (the identity subject), `aud` (the MCP resource, `{PublicBaseUrl}/mcp`), `scope` with `mcp:read`, and `mcp_conn` (the connection id, `AiMcpClaims.ConnectionId`). The package never trusts `sub` or `mcp_conn` alone: the user and the tenant come from the stored connection, bound to the subject.
3. **Token guard.** The host's token endpoint calls `IAiMcpTokenGuard.CheckGrantAsync(connectionId, subject)` on every code exchange and every refresh. On `false`, the host answers `invalid_grant`. A host that skips this call keeps revoked connections usable until their token expires.
4. **Authorize branch.** For an MCP client (`FindClientAsync` returns a client), the authorize endpoint uses `AiMcpConsentFlow`: `ViewAsync` builds the consent view with the tenants from `IAiTenantDirectory`, and `GrantAsync` creates the authorization and the connection after the membership check. The host keeps the redirect handling, the anti-forgery cookie and the OpenIddict request parsing.
5. **Scheme name.** `AddAiMcpAuth(configuration, auth => auth.TokenValidationScheme = "<host scheme>")` names the host scheme that validates the tokens. It is required when `Ai:Mcp:Enabled` is true. Paths under `/connect` and `/.well-known` are exempt from the token isolation, so the host's own endpoints keep working.
6. **Discovery.** The host publishes its authorization server metadata (`/.well-known/oauth-authorization-server`) with `registration_endpoint` = `{PublicBaseUrl}{RegistrationPath}`, `code_challenge_methods_supported` = `S256` only and `token_endpoint_auth_method` = `none`. The package serves the protected resource metadata at `/.well-known/oauth-protected-resource`, and the dynamic client registration at `RegistrationPath` (default `/connect/register`).

Two settings build the public addresses. `Ai:Mcp:PublicBaseUrl` is the address clients reach (the MCP resource and the registration endpoint are built from it). `Ai:Mcp:WebBaseUrl` is the address of the host web pages (links shown in screens and refusals).

To test the host side, derive a class from `AiMcpHostContractTests` in `Dif.Common.AiHarness.Testing.Contracts` and implement `CreateAnonymousClient()` and `McpResource`. The base class checks the metadata, the challenge and the MCP endpoint against the host.

## Screens

The screens are a Razor class library (`Dif.Common.AiHarness.Web`) that talks to the API through `IAiHarnessClient` (`Dif.Common.AiHarness.Client`). The host registers the client over its authenticated `HttpClient`, the web options and its page map.

Provider marks have transparent backgrounds. Coloured marks retain their brand
colours; the monochrome OpenAI image is black in light mode and white in dark
mode, including the system theme, without a white tile or a host override.

`AiHeaderButton` combines the provider connection with the saved tenant status.
Its LED is green (`--aih-led`) when connected and available, grey when disabled,
and red when suspended or in error. The tooltip and accessible name explain the
state even when the provider is still connected. The shared policy and connection
screens notify it after saved changes; a host with custom screens calls
`AiChatSession.NotifyConfigurationChanged()` after a successful change.
Responses from an older tenant or refresh are discarded.

`AiPolicyView.Activity` optionally supplies a host activity fragment receiving
the current `AiPolicyViewModel`. Compose `AiActivityTab` with its `Filters` slot
to add server-side date or capability filters without duplicating the shared log.

<!-- snippet:snippet-screens -->
```csharp
builder.Services.AddAiHarnessWeb();
builder.Services.AddHttpClient("aih-self", client => client.BaseAddress = new Uri("http://localhost/"));
builder.Services.AddAiHarnessClient(services => services.GetRequiredService<IHttpClientFactory>().CreateClient("aih-self"));
builder.Services.AddSingleton<IAiWebHost, TestAiWebHost>();
builder.Services.AddRazorComponents();
builder.Services.AddAntiforgery();
```
<!-- endsnippet -->

- `AddAiHarnessClient(sp => httpClient)` uses the host's authenticated `HttpClient`. Its options set the tenant route segment (default `companies`), the turn timeout (70 seconds by default) and the client texts.
- `AddAiHarnessWeb(options => ...)` sets `ProductName` (the name the screens show in the MCP steps and the consent texts; the package names no product), optional `PageHeader` and `Card` templates so the host keeps its own look, and the view model settings.
- `IAiWebHost` gives the screens the selected tenant (`AiWebTenant(Id, Name, CanAdminister)`, or null), raises `TenantChanged` when the tenant or the caller's right changes, and builds the links: `ConnectionsUrl`, `PolicyUrl(tenantId)` and `ConfirmationUrl(tenantId, actionId)`. `ListMemberNamesAsync(tenantId, cancellationToken)` is optional: it gives the display names of the members of the tenant by user identifier (the one `IAiHostContext.ResolveUserIdAsync` returns), for the action log; without it the log shows the start of the identifier.
- The components do not have a route. The host owns the pages, which keeps its own routes. Each page is a short wrapper, for example `@page "/screens/tenants/{TenantId:guid}/policy"` with `<AiPolicyView TenantId="TenantId" />` and a `[Parameter] public Guid TenantId` property. The views are `AiConnectionsView` (provider cards, MCP connect card), `AiPolicyView` (rights, access and action log in three tabs; a right takes its label from the host texts `right.<Family>.<Level>` and `right.<Family>.<Level>.detail`), `AiActionConfirmView` (one pending action) and `PendingConfirmationDialog`. The chat panel and the header button are placed by the host layout.

The OAuth consent page is rendered by the package on the server, not by these components, because it is reached through a browser redirect before any Blazor circuit exists (see OAuth and MCP).

### Theming

`aih.css` is a static asset of the package (`_content/Dif.Common.AiHarness.Web/aih.css`). Its classes use the `aih-` prefix and read CSS custom properties with fallbacks. The host maps the tokens to its own design tokens in one block:

- Surfaces and text: `--aih-surface`, `--aih-surface-muted`, `--aih-surface-hover`, `--aih-text`, `--aih-text-muted`, `--aih-border`, `--aih-border-strong` (fields and hovered borders).
- Accent and focus: `--aih-accent`, `--aih-accent-text`, `--aih-accent-subtle`, `--aih-focus`.
- Status: `--aih-success`, `--aih-warning`, `--aih-danger`, `--aih-info` and their `-subtle` variants; `--aih-danger-solid` (background of the danger button of a confirmation, under white text) and `--aih-led` (dot of a good state), `--aih-warning-border` (frame of a warning notice).
- Shape and rhythm: `--aih-radius-sm`, `--aih-radius-md`, `--aih-radius-lg`, `--aih-radius-pill`, `--aih-space-1` to `--aih-space-5`, `--aih-font`, `--aih-font-mono`, `--aih-shadow`, `--aih-shadow-sm`, `--aih-target` (minimal touch target), `--aih-panel-width`.

The defaults are the Compta.AI design-system values (light and dark). A host that uses the same values needs no mapping at all; a host with its own palette overrides the tokens.

- **Unlayered rule.** The package defaults and the component classes are unlayered, and their defaults carry zero specificity (`:where(:root)`). Put the host overrides in an unlayered stylesheet, or on `:root` (any unlayered rule wins). A rule inside a cascade layer loses to the package styles.
- **Dark scheme.** It follows `prefers-color-scheme`. A page sets `data-theme="light"` or `data-theme="dark"` on the root to force one (the package rules read the attribute and the host's theme script sets it before the first paint).
- **Panel width.** `--aih-panel-width` (default `320px`) is the width of the chat panel: below 1024 px the panel is `min(var(--aih-panel-width), 100%)` and full width below 768 px; from 1024 px it is sticky at the viewport height. When the host lays the panel in its own grid, size the column with the same token (for example `grid-template-columns: minmax(0, 1fr) var(--aih-panel-width)`), or the panel overlaps the content.
- Keyboard focus is always visible (`--aih-focus`), and the components carry ARIA labels.

### Render mode and host integration

The screens are interactive components (event handlers and the small scripts of `aih-chat.js` and `aih-focus.js`). A page that shows them needs an interactive render mode (Blazor Server or WebAssembly, for example `@rendermode InteractiveServer` on the page or `AddInteractiveServerRenderMode()` in the host). A page rendered only statically shows the markup, but its buttons do nothing.

The host adapts the look with render fragments: `AiHarnessWebOptions.PageHeader` (`RenderFragment<AiPageHeaderModel>`, with the title, subtitle and actions) and `AiHarnessWebOptions.Card` (`RenderFragment<AiCardModel>`, with the title and the content). When the host sets them, the screens render their sections through the host's template; when it does not, the package markup is used. Write the template as a `RenderFragment` in the host's registration:

```csharp
builder.Services.AddAiHarnessWeb(options =>
{
    options.PageHeader = model => builder => { /* the host's header, with model.Title, model.Subtitle and model.Actions */ };
});
```

### Localization

The package ships French (default, neutral culture) and English.

- Screen texts: `Dif.Common.AiHarness.Client/Resources/AiTexts.resx` (French) and `AiTexts.en.resx` (English).
- Server texts (refusals, consent page, local status, the default culture for MCP messages): `Dif.Common.AiHarness/Resources/ServerTexts.resx` and `ServerTexts.en.resx`.
- The lookup order is the host resources first, then the package resources for the current culture, then French. A host replaces a text by giving the same key in its own resource. `AiHarnessClientOptions.Texts.AddResources(resourceManager)` registers a host resource for the screens, and `AiHarnessOptions.Texts.AddResources(resourceManager)` does the same for the server.
- To add a language, add `AiTexts.<culture>.resx` (and `ServerTexts.<culture>.resx`) in the host, register its `ResourceManager`, and keep every key. No package change is needed.
- The host culture files keep every key of the package resources. A key missing from a host culture falls back to the package text of that culture, then to French.
- `AiHarnessOptions.DefaultCulture` (default `fr`) is the culture of server texts when the user's culture is unknown.

## Prompt overrides

`options.Prompt` shapes the system prompt. The generic skeleton and the generic rules (untrusted tool results, confirmations, secrets) are English defaults in code, because the prompt defines behavior.

- `Persona` and `TenantNoun` fill the skeleton (`{persona}`, `{tenantNoun}`).
- `Template` replaces the skeleton. Its tokens are `{persona}`, `{tenantNoun}`, `{tenant}`, `{provider}`, `{rights}` and `{rules}`.
- `AddRule(rule)` adds a host rule after the generic rules.
- `ReplaceGenericRules(rules)` replaces the generic rules. At least one rule is required.

## Configuration

| Key or option | Default | Meaning |
|---|---|---|
| `Ai:Mcp:Enabled` | `false` | Registers the external MCP server and its endpoints. |
| `Ai:Mcp:PublicBaseUrl` | empty | Address clients reach (MCP resource, registration endpoint). |
| `Ai:Mcp:WebBaseUrl` | empty | Address of the host web pages (links). |
| `Ai:Mcp:RequireHttps` | `true` | Requires HTTPS on the MCP endpoints. |
| `Ai:Mcp:ServerName` (`AiMcpOptions.ServerName`) | `ai-harness` | Name announced to MCP clients in `serverInfo`. |
| `Ai:Mcp:RegistrationPath` | `/connect/register` | Dynamic client registration path. |
| `Ai:Mcp:TenantAccessLostAuditAction` | `ai.mcp_tenant_access_lost` | Audit action written when a member loses access to the tenant of a connection. |
| `Ai:Provider:UseFake` (`UseSimulatedProviders`) | `false` | Runs the simulated provider. Refused in Production. |
| `AiHarnessOptions.UntrustedDataSource` | `ai.harness` | Source name of the untrusted-data envelope of tool results. |
| `AiHarnessOptions.DefaultCulture` | `fr` | Culture of server texts when the user's culture is unknown. |
| `Ai:Limits`, `Ai:Models`, `Ai:Onboarding`, `Ai:Local`, `Ai:Providers` | package defaults | Limits, model catalog, onboarding, local engine and provider endpoints. `Ai:Limits:MaxImagesPerTurn` and `Ai:Limits:MaxImageBytes` bound the images of tool results; `Ai:Limits:WebSearchTimeoutSeconds` and `Ai:Limits:MaxWebSearchOutputTokens` bound a web search. |

## Gotchas

- **Tenant membership is enforced by the package.** Every tenant route calls `IAiHostContext.EstablishTenantAsync` for the route's tenant before the handler runs, and answers 403 for a caller who is not an active member (start a conversation, send a message, pending actions, decision, status, ...). A host that already established the same tenant in its own filter (`options.Routes.ConfigureTenantEndpoints`) is not asked again in that request. `EstablishTenantAsync` must check the membership on the host side: the route alone is never trusted.
- **Validation-level rules must be confirmed.** `Validate` and `Transmit` are always confirmed. A stored rule that says `Allowed` for these levels is capped to `RequireConfirmation`. `options.Policy.AlwaysConfirm(...)` can add confirmed levels; no rule can make them automatic. A capability at these levels needs its snapshot and verify functions.
- **Simulated provider.** `UseSimulatedProviders` and `Ai:Provider:UseFake` run a scripted provider for tests and development. The startup check refuses to start in Production with it.
- **Untrusted data source.** Tool results are wrapped in an envelope that carries a `source` name. Set `UntrustedDataSource` to your product name.
- **Server name.** `Ai:Mcp:ServerName` is the `serverInfo.name` that MCP clients receive. Set it to the name your users recognize.
- **Tenant access lost.** When a member loses access to the tenant of an MCP connection, the call is refused and an audit entry with `TenantAccessLostAuditAction` is written. Keep the default or use your own action name.
- **Mandatory ports.** The startup check lists the missing ports. Register every store and the host context before the first request. The order of the calls does not matter (see Registration), but a port registered with `TryAdd*` is ignored when the package default is present.
- **Per-operation conventions.** `options.Routes.ConfigureOperation("SendAiMessage", endpoint => endpoint.RequireAuthorization("ChatPolicy").WithRequestTimeout(TimeSpan.FromMinutes(2)))` adds a convention to one tenant operation, by its endpoint name (`GetAiPolicy`, `SendAiMessage`, `DecideAiAction`, ...). Several calls for the same name apply in order. The membership rule is the package's (see Tenant membership above): an operation convention does not replace it.
- **Unavailable defaults fail closed.** Until a host registers membership, the directory, the reviewer and the MCP ports, members are refused and the consent cannot be granted. This is intended.
- **Token guard.** Call `IAiMcpTokenGuard.CheckGrantAsync` on every token exchange and refresh (see OAuth and MCP, point 3).
- **HTTP rate limiting is a host duty.** The package does not limit the requests per IP: no code reads a per-IP permit setting. The host applies its own limiter (ASP.NET Core `AddRateLimiter` and `RequireRateLimiting`) to the MCP endpoint, the consent page and the registration endpoint. The per-connection and per-user call limits (`Ai:Mcp:Limits`) are enforced by the package.
- **Consent page assets.** `AiMcpOptions.Consent` (`Style`, `HeadScript`, `BodyScript`) are the only inline style and scripts of the consent and error pages. The Content-Security-Policy allows each non-empty asset by its SHA-256 hash, and nothing else (no `unsafe-inline`, no `form-action`). Set them from the host's theme; an empty asset is not emitted.
- **MCP call metrics.** `IAiMcpCallObserver` receives one measurement per `tools/call`: the kind of the tool (read, write, other) and the closed outcome (success, validation, not found, forbidden, unexpected). It never carries the tool name or an argument. The default observer records nothing; register your own to feed your meters.
- **Retention telemetry.** Each retention run opens one root activity on `options.Retention.ActivitySource`, named `options.Retention.ActivityName`, with an error status when it fails. With no source, no activity is opened.

## Upgrade notes

- The package and each of its projects are version `1.0.0`. A breaking change to a port or to a wire contract raises the major version, and the host updates its implementations with it.
- **Frozen wire values.** These values are kept for backward compatibility with the clients that already run, and they never change: the who-can-grant value `CompanyOwner`, the refusal codes `company_access_lost` and `company_not_established` (the constants of `McpRefusalCodes`). A new code gets a new value.
- **Deliberate wire renames.** Compared with the first Compta.AI contract, the tenant route value is `tenantId` (and `tenantName` in the tenant lists) instead of `companyId` and `companyName`; the refusal and error text field is `message`; the paging defaults are page 1 and 20 items (50 for the messages of a conversation). Clients that read the old names must follow these.
- After each upgrade, run the storage contract tests from `Dif.Common.AiHarness.Testing` against your stores, and the MCP host contract tests against your identity setup.
