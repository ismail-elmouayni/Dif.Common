using System.Globalization;
using Dif.Common.Auth;
using Dif.Common.Auth.Api;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.EntityFrameworkCore;
using Dif.Common.Auth.TestHost;
using Dif.Common.Emailing;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Domain;
using Dif.Common.UseCaseHandling.Extensions;
using Dif.Common.UseCaseHandling.Pipeline;
using Dif.Common.UseCaseHandling.Pipeline.Behaviors.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OpenIddict.Server;

// A complete small application on the authentication packages only. The tests run it and the README quotes its regions, so the documentation
// always compiles. Its data lives in memory and its messages are captured instead of sent.
var builder = WebApplication.CreateBuilder(args);

var databaseName = builder.Configuration["Sample:Database"] ?? "sample-auth";
builder.Services.AddDbContext<SampleContext>(options => options
    .UseInMemoryDatabase(databaseName)
    .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

#region snippet-pipeline
builder.Services.AddMediatorPipeline(typeof(Program).Assembly);
builder.Services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthenticationBehavior<,>));
#endregion

builder.Services.AddEmailing(builder.Configuration, builder.Environment, options =>
{
    options.ProductName = "Sample App";
    options.SeedCatalog = () => typeof(Program).Assembly.GetManifestResourceStream("email-templates.json")!;
    options.Templates
        .Add(new EmailTemplateDefinition(EmailTemplateIds.PasswordReset, ["recovery_url", "validity_duration"], [], ["recovery_url"]))
        .Add(new EmailTemplateDefinition(EmailTemplateIds.AccountCreation, ["confirmation_url"], [], ["confirmation_url"]))
        .Add(new EmailTemplateDefinition(EmailTemplateIds.PasswordChanged, ["changed_at"], [], []));
});

#region snippet-registration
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
#endregion

builder.Services.AddSingleton<CapturingEmailSender>();
builder.Services.AddSingleton<IEmailSender>(provider => provider.GetRequiredService<CapturingEmailSender>());

var app = builder.Build();

#region snippet-endpoints
app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapAuthServer();
#endregion

app.MapGet("/sample/caller", (IAuthCaller caller) => new SampleCaller(caller.IsAuthenticated, caller.Subject, caller.Email, caller.AuthorizationId));

app.Run();

/// <summary>The entry point, public so that <c>WebApplicationFactory</c> can start the application.</summary>
public partial class Program;
