namespace Dif.Common.Emailing.EntityFrameworkCore;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Infrastructure;
using FluentResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>Reads and writes the single override row. Every save or delete invalidates the cached effective configuration.</summary>
public sealed partial class EmailServerOverrideStore<TContext>(
    TContext db,
    EmailServerSettingsProvider provider,
    IEmailingEnvironment environment,
    ILogger<EmailServerOverrideStore<TContext>> logger) : IEmailServerOverrideStore
    where TContext : DbContext
{
    private const int _singletonId = 1;

    public async Task<Result<EmailServerOverrideRecord?>> GetAsync(CancellationToken cancellationToken)
    {
        var row = await db.Set<EmailServerOverride>().AsNoTracking().SingleOrDefaultAsync(setting => setting.Id == _singletonId, cancellationToken);
        if (row is null)
        {
            return Result.Ok<EmailServerOverrideRecord?>(null);
        }

        if (!Enum.TryParse<SmtpSecurity>(row.SecureSocket, out var security))
        {
            return Result.Fail<EmailServerOverrideRecord?>(EmailingErrors.Problem(EmailingErrors.ServerNotConfigured, "The stored SMTP override is not valid."));
        }

        var settings = EmailServerSettings.Create(
            row.Host,
            row.Port,
            security,
            row.UserName,
            row.FromAddress,
            row.PublicBaseUrl,
            environment.IsDevelopment);
        if (settings.IsFailed)
        {
            return Result.Fail<EmailServerOverrideRecord?>(EmailingErrors.Problem(EmailingErrors.ServerNotConfigured, "The stored SMTP override is not valid."));
        }

        return Result.Ok<EmailServerOverrideRecord?>(new EmailServerOverrideRecord(settings.Value, row.ProtectedPassword, row.UpdatedAt, row.UpdatedBySubject));
    }

    public async Task<Result> SaveAsync(EmailServerOverrideRecord record, CancellationToken cancellationToken)
    {
        try
        {
            var row = await db.Set<EmailServerOverride>().SingleOrDefaultAsync(setting => setting.Id == _singletonId, cancellationToken);
            if (row is null)
            {
                row = new EmailServerOverride { Id = _singletonId };
                db.Set<EmailServerOverride>().Add(row);
            }

            row.Host = record.Settings.Host;
            row.Port = record.Settings.Port;
            row.SecureSocket = record.Settings.Security.ToString();
            row.UserName = record.Settings.UserName;
            row.ProtectedPassword = record.ProtectedPassword;
            row.FromAddress = record.Settings.FromAddress;
            row.PublicBaseUrl = record.Settings.PublicBaseUrl;
            row.UpdatedAt = record.UpdatedAt;
            row.UpdatedBySubject = record.UpdatedBySubject;
            await db.SaveChangesAsync(cancellationToken);
            provider.Invalidate();
            return Result.Ok();
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // Another writer committed first: the caller must reload and decide again (409), not retry blindly.
            LogWriteFailed(logger, exception.GetType().Name);
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.ServerConflict, "The SMTP configuration changed since it was read; reload it and try again."));
        }
        catch (DbUpdateException exception)
        {
            LogWriteFailed(logger, exception.GetType().Name);
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.ServerWriteFailed, "The SMTP override could not be saved; the previous configuration stays active."));
        }
    }

    public async Task<Result> DeleteAsync(CancellationToken cancellationToken)
    {
        try
        {
            var row = await db.Set<EmailServerOverride>().SingleOrDefaultAsync(setting => setting.Id == _singletonId, cancellationToken);
            if (row is not null)
            {
                db.Set<EmailServerOverride>().Remove(row);
                await db.SaveChangesAsync(cancellationToken);
            }

            provider.Invalidate();
            return Result.Ok();
        }
        catch (DbUpdateConcurrencyException exception)
        {
            LogWriteFailed(logger, exception.GetType().Name);
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.ServerConflict, "The SMTP configuration changed since it was read; reload it and try again."));
        }
        catch (DbUpdateException exception)
        {
            LogWriteFailed(logger, exception.GetType().Name);
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.ServerWriteFailed, "The SMTP override could not be removed."));
        }
    }

    [LoggerMessage(EventId = 2411, Level = LogLevel.Error, Message = "The SMTP override could not be written ({Reason}).")]
    private static partial void LogWriteFailed(ILogger logger, string reason);
}
