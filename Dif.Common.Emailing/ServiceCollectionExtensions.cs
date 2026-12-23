namespace Dif.Common.Emailing;

using Dif.Common.Emailing.Api;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Infrastructure;
using Dif.Common.Emailing.Infrastructure.Dispatch;
using Dif.Common.Emailing.Infrastructure.Server;
using Dif.Common.Emailing.Infrastructure.Templates;
using Dif.Common.UseCaseHandling.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

public static class ServiceCollectionExtensions
{
    public const string TemplatesPathKey = "Emailing:TemplatesPath";

    private const string _providerKey = "Email:Provider";
    private const string _smtpProvider = "Smtp";

    /// <summary>
    /// Registers emailing: the JSON template catalog and its health check, the effective SMTP settings with the stored override, the policy and
    /// probe of the operator API, the sender and the in-process dispatch queue. The host also calls <c>AddMediatorPipeline</c>, once. The host
    /// may register <see cref="IEmailSecretProtector"/>, <see cref="IEmailingCaller"/> and <see cref="IEmailDispatchScope"/> before or after
    /// this call; without them a password is not stored, the operator API is not mapped and a queued message is simply sent.
    /// </summary>
    public static EmailingBuilder AddEmailing(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        Action<EmailingOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(configure);
        var options = new EmailingOptions();
        configure(options);
        Validate(options);
        EmailingApiGuard.ThrowIfEnabledOutsideLocal(configuration, environment, options.LocalEnvironments);

        services.AddHandlers(typeof(ServiceCollectionExtensions).Assembly);
        services.AddSingleton(options);
        services.AddOptions<SmtpEmailOptions>().Bind(configuration.GetSection("Email"));
        services.AddOptions<EmailingTestApiOptions>().Bind(configuration.GetSection("Emailing:TestApi"));
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<EmailingTestApiOptions>>().Value);

        services.AddSingleton(provider => new EmailCatalogOptions
        {
            TemplatesPath = ResolveTemplatesPath(configuration, provider.GetRequiredService<IHostEnvironment>()),
        });
        services.AddSingleton<IEmailTemplateCatalog, JsonEmailTemplateCatalog>();
        services.AddHealthChecks().AddCheck<EmailCatalogHealthCheck>("email-templates");

        services.AddSingleton<EmailServerSettingsProvider>();
        services.AddSingleton<IEmailServerSettingsProvider>(provider => provider.GetRequiredService<EmailServerSettingsProvider>());
        services.TryAddScoped<IEmailServerOverrideStore, UnavailableEmailServerOverrideStore>();
        services.AddSingleton<IEmailingEnvironment, EmailingEnvironment>();
        services.AddSingleton<IEmailServerPolicy, EmailServerPolicy>();
        services.AddSingleton<IEmailServerProbe, SmtpEmailProbe>();
        services.TryAddSingleton(TimeProvider.System);

        services.TryAddScoped<IEmailSecretProtector, UnavailableEmailSecretProtector>();
        services.TryAddScoped<IEmailingCaller, UnavailableEmailingCaller>();
        services.TryAddSingleton<IEmailDispatchScope, PassThroughEmailDispatchScope>();

        services.AddScoped<IEmailSender>(provider => configuration[_providerKey] == _smtpProvider
            ? ActivatorUtilities.CreateInstance<SmtpEmailSender>(provider)
            : ActivatorUtilities.CreateInstance<LoggingEmailSender>(provider));
        services.AddSingleton<EmailDispatchChannel>();
        services.AddSingleton<IEmailDispatcher>(provider => provider.GetRequiredService<EmailDispatchChannel>());
        services.AddHostedService<EmailDispatchService>();
        return new EmailingBuilder(services);
    }

    private static void Validate(EmailingOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ProductName))
        {
            throw new InvalidOperationException($"{nameof(EmailingOptions)}.{nameof(EmailingOptions.ProductName)} is required.");
        }

        if (options.TestEmail is { } test && options.Templates.Find(test.TemplateId) is null)
        {
            throw new InvalidOperationException($"{nameof(EmailingOptions)}.{nameof(EmailingOptions.TestEmail)} names the template '{test.TemplateId}', which is not declared.");
        }
    }

    private static string ResolveTemplatesPath(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration[TemplatesPathKey];
        var relative = string.IsNullOrWhiteSpace(configured) ? Path.Combine("App_Data", "email-templates.json") : configured;
        return Path.GetFullPath(Path.Combine(environment.ContentRootPath, relative));
    }
}
