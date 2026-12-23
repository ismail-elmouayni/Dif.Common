namespace Dif.Common.Emailing.Application;

using FluentResults;

/// <summary>
/// The effective SMTP configuration: the persisted override when present, otherwise the appsettings baseline. Fails with
/// <c>password_unreadable</c> when the stored password cannot be decrypted; a send then refuses rather than sending unauthenticated.
/// </summary>
public interface IEmailServerSettingsProvider
{
    Task<Result<EffectiveEmailServer>> GetAsync(CancellationToken cancellationToken);
}
