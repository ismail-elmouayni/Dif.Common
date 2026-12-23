namespace Dif.Common.Auth.TestHost;

using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>
/// Records outbound templated mail instead of sending it. Tests read the single-use tokens from the captured links, never from logs. Recovery
/// mail is dispatched in the background, so tests wait for it with <see cref="WaitForResetAsync"/>.
/// </summary>
public sealed class CapturingEmailSender : IEmailSender
{
    private readonly object _gate = new();
    private readonly List<TemplatedEmail> _sent = [];

    public IReadOnlyList<TemplatedEmail> Sent
    {
        get
        {
            lock (_gate)
            {
                return _sent.ToList();
            }
        }
    }

    public List<ConfirmationCapture> Confirmations => Sent
        .Where(message => message.TemplateId == EmailTemplateIds.AccountCreation)
        .Select(message => new ConfirmationCapture(message.To, QueryValue(message, "confirmation_url", "userId"), QueryValue(message, "confirmation_url", "token")))
        .ToList();

    public List<ResetCapture> Resets => Sent
        .Where(message => message.TemplateId == EmailTemplateIds.PasswordReset)
        .Select(message => new ResetCapture(message.To, QueryValue(message, "recovery_url", "token"), message.Context.Values["recovery_url"]))
        .ToList();

    public Task<Result> SendAsync(ComposedEmail message, CancellationToken cancellationToken) => Task.FromResult(Result.Ok());

    public Task<Result> SendAsync(TemplatedEmail message, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _sent.Add(message);
        }

        return Task.FromResult(Result.Ok());
    }

    /// <summary>Waits until a reset email for <paramref name="email"/> has been dispatched, then returns it.</summary>
    public async Task<ResetCapture> WaitForResetAsync(string email, int timeoutMilliseconds = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
        while (DateTime.UtcNow < deadline)
        {
            var match = Resets.LastOrDefault(reset => reset.To == email);
            if (match is not null)
            {
                return match;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException("No password reset email was dispatched for the address.");
    }

    private static string QueryValue(TemplatedEmail message, string linkKey, string name) =>
        System.Web.HttpUtility.ParseQueryString(new Uri(message.Context.Values[linkKey]).Query)[name]
        ?? throw new InvalidOperationException($"The captured link has no '{name}' parameter.");
}

public sealed record ConfirmationCapture(string To, string UserId, string Token);

public sealed record ResetCapture(string To, string Token, string Url);
