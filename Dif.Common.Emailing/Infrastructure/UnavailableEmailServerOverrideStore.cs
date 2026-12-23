namespace Dif.Common.Emailing.Infrastructure;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>The default when the host registers no storage: the baseline applies and an override is refused.</summary>
internal sealed class UnavailableEmailServerOverrideStore : IEmailServerOverrideStore
{
    public Task<Result<EmailServerOverrideRecord?>> GetAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Result.Ok<EmailServerOverrideRecord?>(null));

    public Task<Result> SaveAsync(EmailServerOverrideRecord record, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Fail(EmailingErrors.Problem(EmailingErrors.ServerWriteFailed, "The SMTP override cannot be saved: the host registers no storage.")));

    public Task<Result> DeleteAsync(CancellationToken cancellationToken) => Task.FromResult(Result.Ok());
}
