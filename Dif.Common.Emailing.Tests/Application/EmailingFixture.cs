namespace Dif.Common.Emailing.Tests.Application;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Application.Server.CheckEmailServer;
using Dif.Common.Emailing.Application.Server.ClearEmailServerOverride;
using Dif.Common.Emailing.Application.Server.GetEmailServer;
using Dif.Common.Emailing.Application.Server.SendTestEmail;
using Dif.Common.Emailing.Application.Server.UpdateEmailServer;
using Dif.Common.Emailing.Application.Templates.GetEmailTemplate;
using Dif.Common.Emailing.Application.Templates.ListEmailTemplates;
using Dif.Common.Emailing.Application.Templates.PreviewEmailTemplate;
using Dif.Common.Emailing.Application.Templates.UpdateEmailTemplate;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Tests.Support;
using FluentResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

/// <summary>Shared scenario builder for the emailing use cases: catalog, override store, policy, probe, sender and the operator identity.</summary>
public sealed class EmailingFixture
{
    public const string OperatorEmail = "operator@example.test";
    public const string OperatorSubject = "operator-1";
    public static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 30, 0, TimeSpan.Zero);

    public InMemoryEmailTemplateCatalog Catalog { get; } = new();
    public FakeEmailServerOverrideStore Store { get; } = new();
    public FakeEmailSecretProtector Protector { get; } = new();
    public IEmailSecretProtector SecretProtector { get; private set; }
    public FakeEmailServerSettingsProvider Provider { get; }
    public FakeEmailingCaller Caller { get; } = new(OperatorSubject, OperatorEmail);
    public Mock<IEmailServerPolicy> Policy { get; } = new();
    public Mock<IEmailServerProbe> Probe { get; } = new();
    public Mock<IEmailSender> Sender { get; } = new();
    public List<TemplatedEmail> Sent { get; } = [];
    public FakeTimeProvider Clock { get; } = new(Now);
    public EmailingOptions Options { get; } = EmailTemplateIds.Options();
    public FakeEmailingEnvironment Environment { get; }

    public EmailingFixture(bool isDevelopment = true)
    {
        Environment = new FakeEmailingEnvironment(isDevelopment);
        Options.TestEmail = new TestEmailOptions(EmailTemplateIds.PasswordReset, services => new Dictionary<string, string>
        {
            ["validity_duration"] = "60 minutes",
            ["changed_at"] = services.GetRequiredService<TimeProvider>().GetUtcNow().ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
        });
        SecretProtector = Protector;
        Provider = new FakeEmailServerSettingsProvider(Store, Protector);
        Policy.Setup(x => x.ValidateHostAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Ok());
        Policy.Setup(x => x.ValidateRecipient(It.IsAny<string>(), It.IsAny<string?>()))
            .Returns((string recipient, string? operatorEmail) => string.Equals(recipient, operatorEmail, StringComparison.OrdinalIgnoreCase)
                ? Result.Ok(operatorEmail!.ToLowerInvariant())
                : Result.Fail<string>(EmailingErrors.Problem(EmailingErrors.RecipientNotAllowed, "The recipient is not approved.", "To")));
        Sender
            .Setup(x => x.SendAsync(It.IsAny<TemplatedEmail>(), It.IsAny<CancellationToken>()))
            .Callback<TemplatedEmail, CancellationToken>((message, _) => Sent.Add(message))
            .ReturnsAsync(Result.Ok());
    }

    public static EmailTemplate[] DefaultTemplates() =>
    [
        EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordReset,
            "Reinitialisation",
            "Reinitialisez votre mot de passe Compta.AI",
            "Lien : {{recovery_url}} ({{validity_duration}})",
            "<a href=\"{{recovery_url}}\">Reinitialiser</a> {{validity_duration}}",
            EmailTemplateIds.MandatoryKeys(EmailTemplateIds.PasswordReset),
            1).Value,
        EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.AccountCreation,
            "Confirmation",
            "Confirmez votre compte Compta.AI",
            "Confirmez : {{confirmation_url}}",
            "<a href=\"{{confirmation_url}}\">Confirmer</a>",
            EmailTemplateIds.MandatoryKeys(EmailTemplateIds.AccountCreation),
            1).Value,
        EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordChanged,
            "Mot de passe modifie",
            "Votre mot de passe Compta.AI a ete modifie",
            "Modifie le {{changed_at}}",
            "<p>Modifie le {{changed_at}}</p>",
            EmailTemplateIds.MandatoryKeys(EmailTemplateIds.PasswordChanged),
            1).Value,
    ];

    public static EffectiveEmailServer BaselineServer() =>
        new(
            EmailServerSettings.Create("smtp.example.test", 587, SmtpSecurity.StartTls, null, "no-reply@example.test", "https://app.example.test", isDevelopment: false).Value,
            Password: null,
            Source: EmailServerSource.Baseline);

    public static EmailServerOverrideRecord OverrideRecord(string? protectedPassword = "enc(old-secret)", string? userName = "mailer") =>
        new(
            EmailServerSettings.Create("mail.example.test", 587, SmtpSecurity.StartTls, userName, "no-reply@example.test", "https://app.example.test", isDevelopment: false).Value,
            protectedPassword,
            Now,
            OperatorSubject);

    public static RecordingLogger<T> Logger<T>() => new();

    public CheckEmailServerCommandHandler CreateCheckEmailServerSut(RecordingLogger<CheckEmailServerCommandHandler>? logger = null) =>
        new(Provider, Policy.Object, Probe.Object, Caller, logger ?? Logger<CheckEmailServerCommandHandler>());

    public GetEmailServerQueryHandler CreateGetEmailServerSut() => new(Provider);

    public ClearEmailServerOverrideCommandHandler CreateClearEmailServerOverrideSut() =>
        new(Store, Caller, Logger<ClearEmailServerOverrideCommandHandler>());

    public UpdateEmailServerCommandHandler CreateUpdateEmailServerSut(RecordingLogger<UpdateEmailServerCommandHandler>? logger = null) =>
        new(Store, Provider, Policy.Object, SecretProtector, Environment, Caller, Clock, logger ?? Logger<UpdateEmailServerCommandHandler>());

    public SendTestEmailCommandHandler CreateSendTestEmailSut() =>
        new(
            Provider,
            Policy.Object,
            Catalog,
            Sender.Object,
            Caller,
            Options,
            new ServiceCollection().AddSingleton<TimeProvider>(Clock).BuildServiceProvider(),
            Logger<SendTestEmailCommandHandler>());

    public ListEmailTemplatesQueryHandler CreateListEmailTemplatesSut() => new(Catalog);

    public GetEmailTemplateQueryHandler CreateGetEmailTemplateSut() => new(Catalog);

    public PreviewEmailTemplateQueryHandler CreatePreviewEmailTemplateSut() => new(Catalog, Environment);

    public UpdateEmailTemplateCommandHandler CreateUpdateEmailTemplateSut() => new(Catalog, Caller, Logger<UpdateEmailTemplateCommandHandler>());

    /// <summary>The state of a host that registers no secret protection.</summary>
    public EmailingFixture WithoutSecretProtection()
    {
        SecretProtector = new UnavailableEmailSecretProtector();
        return this;
    }

    public EmailTemplate Template(string id) => Catalog.Templates.Single(template => template.Id == id);
}

/// <summary>Development flag for the emailing use cases (HTTP links allowed in development only).</summary>
public sealed class FakeEmailingEnvironment(bool isDevelopment) : IEmailingEnvironment
{
    public bool IsDevelopment { get; } = isDevelopment;
}

/// <summary>The operator of the use cases.</summary>
public sealed class FakeEmailingCaller(string? subject, string? email) : IEmailingCaller
{
    public string? Subject { get; } = subject;

    public string? Email { get; } = email;
}
