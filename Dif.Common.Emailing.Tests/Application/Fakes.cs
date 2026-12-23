namespace Dif.Common.Emailing.Tests.Application;

using Dif.Common.ResultExtensions.Errors;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>Catalog double with the same version rule as the real one: a stale expected version is refused.</summary>
public sealed class InMemoryEmailTemplateCatalog : IEmailTemplateCatalog
{
    public List<EmailTemplate> Templates { get; } = [.. EmailingFixture.DefaultTemplates()];

    public bool FailWrites { get; set; }

    public Result<EmailTemplateSnapshot> Current => Result.Ok(new EmailTemplateSnapshot(Templates.ToList()));

    public Task<Result<EmailTemplate>> UpdateAsync(EmailTemplate updated, int expectedVersion, CancellationToken cancellationToken)
    {
        var existing = Templates.Single(template => template.Id == updated.Id);
        if (existing.Version != expectedVersion)
        {
            return Task.FromResult(Result.Fail<EmailTemplate>(new ConflictError("The template was changed by someone else.", updated.Id)));
        }

        if (FailWrites)
        {
            return Task.FromResult(Result.Fail<EmailTemplate>(EmailingErrors.Problem(EmailingErrors.CatalogWriteFailed, "The catalog could not be written.")));
        }

        Templates[Templates.IndexOf(existing)] = updated;
        return Task.FromResult(Result.Ok(updated));
    }
}

/// <summary>Single-row override store double. Saves can be made to fail to prove the previous configuration stays active.</summary>
public sealed class FakeEmailServerOverrideStore : IEmailServerOverrideStore
{
    public EmailServerOverrideRecord? Record { get; set; }

    public List<EmailServerOverrideRecord> Saves { get; } = [];

    public bool Deleted { get; private set; }

    public bool FailSaves { get; set; }

    public Task<Result<EmailServerOverrideRecord?>> GetAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Result.Ok(Record));

    public Task<Result> SaveAsync(EmailServerOverrideRecord record, CancellationToken cancellationToken)
    {
        if (FailSaves)
        {
            return Task.FromResult(Result.Fail(EmailingErrors.Problem(EmailingErrors.CatalogWriteFailed, "The override could not be saved.")));
        }

        Saves.Add(record);
        Record = record;
        return Task.FromResult(Result.Ok());
    }

    public Task<Result> DeleteAsync(CancellationToken cancellationToken)
    {
        Deleted = true;
        Record = null;
        return Task.FromResult(Result.Ok());
    }
}

/// <summary>Reads the override the way the real provider does: recovers the stored password with the same purpose.</summary>
public sealed class FakeEmailServerSettingsProvider(FakeEmailServerOverrideStore store, FakeEmailSecretProtector protector) : IEmailServerSettingsProvider
{
    public Task<Result<EffectiveEmailServer>> GetAsync(CancellationToken cancellationToken)
    {
        if (store.Record is null)
        {
            return Task.FromResult(Result.Ok(EmailingFixture.BaselineServer()));
        }

        string? password = null;
        if (store.Record.ProtectedPassword is not null)
        {
            var plaintext = protector.Unprotect(store.Record.ProtectedPassword, EmailSecretPurposes.SmtpPassword);
            if (plaintext.IsFailed)
            {
                return Task.FromResult(Result.Fail<EffectiveEmailServer>(EmailingErrors.Problem(EmailingErrors.PasswordUnreadable, "The stored SMTP password cannot be read.")));
            }

            password = plaintext.Value;
        }

        return Task.FromResult(Result.Ok(new EffectiveEmailServer(
            store.Record.Settings,
            password,
            EmailServerSource.Override,
            store.Record.UpdatedAt,
            store.Record.UpdatedBySubject)));
    }
}

/// <summary>Reversible test cipher: the envelope is visible in assertions, the real cipher belongs to the host.</summary>
public sealed class FakeEmailSecretProtector : IEmailSecretProtector
{
    public Result<string> Protect(string plaintext, string purpose) =>
        purpose == EmailSecretPurposes.SmtpPassword ? Result.Ok("enc(" + plaintext + ")") : Result.Fail<string>("wrong purpose");

    public Result<string> Unprotect(string protectedValue, string purpose) =>
        purpose == EmailSecretPurposes.SmtpPassword && protectedValue.StartsWith("enc(", StringComparison.Ordinal) && protectedValue.EndsWith(')')
            ? Result.Ok(protectedValue[4..^1])
            : Result.Fail<string>("bad envelope");
}
