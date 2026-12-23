namespace Dif.Common.Emailing.Application;

using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>
/// The operator-editable template catalog. <see cref="Current"/> fails explicitly when the catalog is invalid or unreadable (never a
/// hard-coded fallback). <see cref="UpdateAsync"/> persists atomically and reports success only after persistence.
/// </summary>
public interface IEmailTemplateCatalog
{
    Result<EmailTemplateSnapshot> Current { get; }

    Task<Result<EmailTemplate>> UpdateAsync(EmailTemplate updated, int expectedVersion, CancellationToken cancellationToken);
}
