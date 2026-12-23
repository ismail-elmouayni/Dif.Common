namespace Dif.Common.Emailing.Application;

using Dif.Common.Emailing.Contracts;

/// <summary>Connect, TLS and authentication against the server, without sending mail. Steps carry sanitized codes only.</summary>
public interface IEmailServerProbe
{
    Task<IReadOnlyList<EmailCheckStepResponse>> CheckAsync(EffectiveEmailServer server, CancellationToken cancellationToken);
}
