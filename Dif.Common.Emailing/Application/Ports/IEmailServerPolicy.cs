namespace Dif.Common.Emailing.Application;

using FluentResults;

/// <summary>
/// Allow-lists for the test-only emailing API: the SMTP host must be approved and must not resolve to a loopback, private, link-local
/// or metadata address (unless explicitly allowed). Recipients are the calling operator or an approved domain.
/// </summary>
public interface IEmailServerPolicy
{
    Task<Result> ValidateHostAsync(string host, CancellationToken cancellationToken);

    /// <summary>The validated, normalized address the message must be sent to.</summary>
    Result<string> ValidateRecipient(string recipient, string? operatorEmail);
}
