namespace Dif.Common.Emailing.Application;

using FluentResults;

/// <summary>Single-row persistence of the SMTP override. Saving and deleting invalidate the effective-settings cache.</summary>
public interface IEmailServerOverrideStore
{
    Task<Result<EmailServerOverrideRecord?>> GetAsync(CancellationToken cancellationToken);

    Task<Result> SaveAsync(EmailServerOverrideRecord record, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(CancellationToken cancellationToken);
}
