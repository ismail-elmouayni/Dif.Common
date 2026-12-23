namespace Dif.Common.Emailing.Application.Messaging;

using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>
/// Outbound email port. Implementations must never log recipient addresses, tokens, links or rendered content. Templated mail is
/// rendered from the catalog and sent with the configured SMTP settings; an invalid catalog or unreadable settings fail explicitly.
/// </summary>
public interface IEmailSender
{
    Task<Result> SendAsync(TemplatedEmail message, CancellationToken cancellationToken);

    /// <summary>Sends a message the host wrote itself.</summary>
    Task<Result> SendAsync(ComposedEmail message, CancellationToken cancellationToken);
}
