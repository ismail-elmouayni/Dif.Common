# Dif.Common.Emailing

Emailing for .NET 8 applications: a versioned JSON template catalog, sending over SMTP, an in-process dispatch queue, SMTP settings that an operator can override, and an operator API for local environments. The package has no dependency on any product and none on a database; `Dif.Common.Emailing.EntityFrameworkCore` stores the SMTP override.

The snippets come from `Dif.Common.Emailing.Tests/SampleHost.cs` and are checked by `ReadmeSnippetTests`.

## Registration

<!-- snippet:snippet-registration -->
```csharp
EmailingApiGuard.ThrowIfEnabledOutsideLocal(builder.Configuration, builder.Environment, ["Local"]);

builder.Services.AddMediatorPipeline(typeof(SampleHost).Assembly);
builder.Services
    .AddEmailing(builder.Configuration, builder.Environment, options =>
    {
        options.ProductName = "Sample App";
        options.LocalEnvironments.Add("Local");
        options.ApiPolicy = OperatorPolicy;
        options.SeedCatalog = () => typeof(SampleHost).Assembly.GetManifestResourceStream("sample-templates.json")!;
        options.Templates
            .Add(new EmailTemplateDefinition("password-reset", ["recovery_url", "validity_duration"], [], ["recovery_url"]))
            .Add(new EmailTemplateDefinition("account-creation", ["confirmation_url"], ["logo_url"], ["confirmation_url", "logo_url"]))
            .Add(new EmailTemplateDefinition("password-changed", ["changed_at"], [], []));
        options.TestEmail = new TestEmailOptions("password-reset", services => new Dictionary<string, string>
        {
            ["validity_duration"] = ValidityText.Format(TimeSpan.FromHours(1)),
            ["changed_at"] = services.GetRequiredService<TimeProvider>().GetUtcNow().ToString("u", CultureInfo.InvariantCulture),
        });
    })
    .AddEntityFrameworkStore<SampleContext>();
```
<!-- endsnippet -->

| Option | Meaning |
|---|---|
| `ProductName` | Sender name of templated messages. Mandatory. |
| `LocalEnvironments` | Environments treated as local next to `Development`: http links, the loopback server and the operator API are allowed there. |
| `ApiPolicy` | Authorization policy of the operator API. Mandatory when the API is enabled. |
| `Templates` | The templates, in catalog order: mandatory keys, optional keys and link keys. A link value must be an absolute URL; a mandatory link must appear in both bodies. |
| `SeedCatalog` | The catalog written when no file exists. Without it, a missing file makes the catalog unavailable. |
| `TestEmail` | Template and synthetic values of the test email. |

## Ports of the host

<!-- snippet:snippet-ports -->
```csharp
builder.Services.AddDataProtection();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IEmailSecretProtector, SampleSecretProtector>();
builder.Services.AddScoped<IEmailingCaller, SampleCaller>();
```
<!-- endsnippet -->

`IEmailSecretProtector` protects the stored SMTP password. Without it, a password is refused and nothing is saved.

<!-- snippet:snippet-protector -->
```csharp
internal sealed class SampleSecretProtector(IDataProtectionProvider provider) : IEmailSecretProtector
{
    public Result<string> Protect(string plaintext, string purpose) => Result.Ok(provider.CreateProtector(purpose).Protect(plaintext));

    public Result<string> Unprotect(string protectedValue, string purpose)
    {
        try
        {
            return Result.Ok(provider.CreateProtector(purpose).Unprotect(protectedValue));
        }
        catch (CryptographicException)
        {
            return Result.Fail<string>("The value cannot be read.");
        }
    }
}
```
<!-- endsnippet -->

`IEmailingCaller` identifies the operator in the audit lines. The operator API refuses to be mapped without it.

<!-- snippet:snippet-caller -->
```csharp
internal sealed class SampleCaller(IHttpContextAccessor accessor) : IEmailingCaller
{
    public string? Subject => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? Email => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.Email);
}
```
<!-- endsnippet -->

`IEmailDispatchScope` (optional, singleton) wraps the sending of each queued message, for example in a trace.

## Storage

<!-- snippet:snippet-context -->
```csharp
internal sealed class SampleContext(DbContextOptions<SampleContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyEmailing();
}
```
<!-- endsnippet -->

`ApplyEmailing` maps the `EmailServerOverrides` table (PostgreSQL). The host owns the migration.

## Sending

- `IEmailDispatcher.TryEnqueue(TemplatedEmail)` queues a message and returns at once. The queue is in memory: it holds 100 messages, drops the oldest one when full, and is lost at shutdown.
- `IEmailSender.SendAsync(TemplatedEmail)` renders a template and sends it now.
- `IEmailSender.SendAsync(ComposedEmail)` sends a message the host wrote. `Kind` is written to the logs: never put an address in it.

No password, recipient address, link or content is written to the logs.

## Operator API

<!-- snippet:snippet-endpoints -->
```csharp
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapEmailingApi();
```
<!-- endsnippet -->

`MapEmailingApi` maps `/emailing/*` only when `Emailing:TestApi:Enabled` is `true`, and refuses to start outside the local environments. `AddEmailingRateLimiter` limits it by client address. A host that already has a global limiter calls `EmailingRateLimits.TryGetPartition` inside it.

## Configuration

| Key | Meaning |
|---|---|
| `Email:Provider` | `Smtp` sends; any other value only logs. |
| `Email:*` | Baseline SMTP settings (`SmtpEmailOptions`). |
| `Emailing:TemplatesPath` | Catalog file; default `App_Data/email-templates.json` under the content root. |
| `Emailing:TestApi:Enabled` | Maps the operator API. |
| `Emailing:TestApi:PermitsPerMinute` | Calls per minute and client address; default 10. |
| `Emailing:TestApi:AllowedHosts`, `AllowedRecipientDomains`, `AllowPrivateHosts` | What the operator may connect and send to. |
