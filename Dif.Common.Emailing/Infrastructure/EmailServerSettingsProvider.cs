namespace Dif.Common.Emailing.Infrastructure;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using FluentResults;
using MailKit.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

/// <summary>
/// The effective SMTP configuration: the stored override when present, otherwise the <c>Email</c> baseline. Successful reads are cached
/// until the override is saved or deleted; failures are not cached, so a transient database error does not stick. The stored password is
/// decrypted here with the emailing purpose, and a value that cannot be decrypted fails with <c>password_unreadable</c>.
/// </summary>
public sealed class EmailServerSettingsProvider(
    IOptions<SmtpEmailOptions> baseline,
    IEmailingEnvironment environment,
    IServiceScopeFactory scopes) : IEmailServerSettingsProvider, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _cacheLock = new();
    private volatile EffectiveEmailServer? _cached;

    /// <summary>Bumped by every <see cref="Invalidate"/>; a load that started earlier must not cache what it read.</summary>
    private long _generation;

    public async Task<Result<EffectiveEmailServer>> GetAsync(CancellationToken cancellationToken)
    {
        var cached = _cached;
        if (cached is not null)
        {
            return Result.Ok(cached);
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_cached is not null)
            {
                return Result.Ok(_cached);
            }

            var generation = Volatile.Read(ref _generation);
            var loaded = await LoadAsync(cancellationToken);
            if (loaded.IsSuccess)
            {
                StoreIfCurrent(loaded.Value, generation);
            }

            return loaded;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    /// <summary>Drops the cached view so the next read sees the saved or deleted override. An in-flight load is discarded.</summary>
    public void Invalidate()
    {
        lock (_cacheLock)
        {
            _generation++;
            _cached = null;
        }
    }

    private void StoreIfCurrent(EffectiveEmailServer loaded, long generation)
    {
        lock (_cacheLock)
        {
            if (generation == _generation)
            {
                _cached = loaded;
            }
        }
    }

    private async Task<Result<EffectiveEmailServer>> LoadAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IEmailServerOverrideStore>();
        var stored = await store.GetAsync(cancellationToken);
        if (stored.IsFailed)
        {
            return Result.Fail<EffectiveEmailServer>(stored.Errors);
        }

        if (stored.Value is null)
        {
            return Baseline();
        }

        string? password = null;
        if (stored.Value.ProtectedPassword is not null)
        {
            var protector = scope.ServiceProvider.GetRequiredService<IEmailSecretProtector>();
            var plaintext = protector.Unprotect(stored.Value.ProtectedPassword, EmailSecretPurposes.SmtpPassword);
            if (plaintext.IsFailed)
            {
                return Result.Fail<EffectiveEmailServer>(EmailingErrors.Problem(EmailingErrors.PasswordUnreadable, "The stored SMTP password cannot be read; re-enter it."));
            }

            password = plaintext.Value;
        }

        var record = stored.Value;
        return Result.Ok(new EffectiveEmailServer(record.Settings, password, EmailServerSource.Override, record.UpdatedAt, record.UpdatedBySubject));
    }

    private Result<EffectiveEmailServer> Baseline()
    {
        var options = baseline.Value;
        var security = ToDomainSecurity(options.SecureSocket);
        if (security.IsFailed)
        {
            return Result.Fail<EffectiveEmailServer>(security.Errors);
        }

        var settings = EmailServerSettings.Create(
            options.Host,
            options.Port,
            security.Value,
            string.IsNullOrWhiteSpace(options.UserName) ? null : options.UserName,
            options.FromAddress,
            options.PublicBaseUrl,
            environment.IsDevelopment);
        if (settings.IsFailed)
        {
            return Result.Fail<EffectiveEmailServer>(EmailingErrors.Problem(EmailingErrors.ServerNotConfigured, "The baseline SMTP configuration is incomplete or invalid."));
        }

        var password = string.IsNullOrEmpty(options.Password) ? null : options.Password;
        return Result.Ok(new EffectiveEmailServer(settings.Value, password, EmailServerSource.Baseline));
    }

    private static Result<SmtpSecurity> ToDomainSecurity(SecureSocketOptions socket) => socket switch
    {
        SecureSocketOptions.None => SmtpSecurity.None,
        SecureSocketOptions.Auto => SmtpSecurity.Auto,
        SecureSocketOptions.SslOnConnect => SmtpSecurity.SslOnConnect,
        SecureSocketOptions.StartTls => SmtpSecurity.StartTls,
        SecureSocketOptions.StartTlsWhenAvailable => SmtpSecurity.StartTlsWhenAvailable,
        _ => Result.Fail<SmtpSecurity>(EmailingErrors.Problem(EmailingErrors.ServerNotConfigured, "The baseline transport security is not supported.")),
    };
}
