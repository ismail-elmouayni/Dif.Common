namespace Dif.Common.Emailing.Tests;

using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Dif.Common.Emailing.Api;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.EntityFrameworkCore;
using Dif.Common.UseCaseHandling.Extensions;
using FluentResults;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// A minimal application that uses the emailing packages only. The API tests run it, and the README quotes its regions, so the documentation
/// always compiles.
/// </summary>
internal static class SampleHost
{
    public const string OperatorPolicy = "operator";

    /// <summary>Builds the application. <paramref name="customize"/> runs last, so a test may replace a service.</summary>
    public static WebApplication Build(string environment, IReadOnlyDictionary<string, string?> settings, Action<WebApplicationBuilder> customize)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(settings);

        #region snippet-registration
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
        #endregion

        #region snippet-ports
        builder.Services.AddDataProtection();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<IEmailSecretProtector, SampleSecretProtector>();
        builder.Services.AddScoped<IEmailingCaller, SampleCaller>();
        #endregion

        builder.Services.AddEmailingRateLimiter(builder.Configuration);
        builder.Services.AddAuthentication(TestAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, _ => { });
        builder.Services.AddAuthorizationBuilder().AddPolicy(OperatorPolicy, policy => policy.RequireClaim(OperatorPolicy));
        customize(builder);

        var app = builder.Build();
        #region snippet-endpoints
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapEmailingApi();
        #endregion
        return app;
    }
}

#region snippet-context
internal sealed class SampleContext(DbContextOptions<SampleContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyEmailing();
}
#endregion

#region snippet-protector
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
#endregion

#region snippet-caller
internal sealed class SampleCaller(IHttpContextAccessor accessor) : IEmailingCaller
{
    public string? Subject => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? Email => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.Email);
}
#endregion

/// <summary>Reads the caller from request headers. Without the subject header the request is anonymous.</summary>
internal sealed class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string SubjectHeader = "X-Test-Subject";
    public const string EmailHeader = "X-Test-Email";
    public const string OperatorHeader = "X-Test-Operator";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var subject = Request.Headers[SubjectHeader].ToString();
        if (subject.Length == 0)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, subject), new(ClaimTypes.Email, Request.Headers[EmailHeader].ToString()) };
        if (Request.Headers[OperatorHeader] == "true")
        {
            claims.Add(new Claim(SampleHost.OperatorPolicy, "true"));
        }

        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName)), SchemeName)));
    }
}
