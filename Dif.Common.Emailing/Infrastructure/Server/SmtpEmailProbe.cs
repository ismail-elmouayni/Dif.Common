namespace Dif.Common.Emailing.Infrastructure.Server;

using System.Net.Sockets;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Infrastructure;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;

/// <summary>
/// Connect, TLS and authentication against the server without sending mail. Each step reports a sanitized code (<c>connection_failed</c>,
/// <c>tls_failed</c>, <c>auth_failed</c>, <c>timeout</c>); the server's own text is never returned. The run is bounded by one timeout.
/// </summary>
public sealed partial class SmtpEmailProbe : IEmailServerProbe
{
    private static readonly TimeSpan _defaultTimeout = TimeSpan.FromSeconds(10);
    private readonly ILogger<SmtpEmailProbe> _logger;
    private readonly TimeSpan _timeout;

    public SmtpEmailProbe(ILogger<SmtpEmailProbe> logger)
        : this(logger, _defaultTimeout)
    {
    }

    internal SmtpEmailProbe(ILogger<SmtpEmailProbe> logger, TimeSpan timeout)
    {
        _logger = logger;
        _timeout = timeout;
    }

    public async Task<IReadOnlyList<EmailCheckStepResponse>> CheckAsync(EffectiveEmailServer server, CancellationToken cancellationToken)
    {
        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bounded.CancelAfter(_timeout);
        var steps = new List<EmailCheckStepResponse>();
        using var client = new SmtpClient();
        try
        {
            await client.ConnectAsync(server.Settings.Host, server.Settings.Port, SmtpMessageFactory.ToSocketOptions(server.Settings.Security), bounded.Token);
            steps.Add(new EmailCheckStepResponse("connect", true, null));
            steps.Add(server.Settings.Security == SmtpSecurity.None
                ? new EmailCheckStepResponse("tls", false, null, Skipped: true)
                : new EmailCheckStepResponse("tls", true, null));
        }
        catch (SslHandshakeException)
        {
            steps.Add(new EmailCheckStepResponse("connect", true, null));
            steps.Add(new EmailCheckStepResponse("tls", false, "tls_failed"));
            return steps;
        }
        catch (Exception exception) when (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogStep(_logger, "connect", "timeout");
            steps.Add(new EmailCheckStepResponse("connect", false, "timeout"));
            return steps;
        }
        catch (Exception exception) when (exception is SocketException or IOException or ProtocolException or SmtpCommandException)
        {
            LogStep(_logger, "connect", "connection_failed");
            steps.Add(new EmailCheckStepResponse("connect", false, "connection_failed"));
            return steps;
        }

        steps.Add(await AuthenticateAsync(client, server, bounded.Token, cancellationToken));
        await TryQuitAsync(client, bounded.Token);
        return steps;
    }

    private static async Task<EmailCheckStepResponse> AuthenticateAsync(
        SmtpClient client,
        EffectiveEmailServer server,
        CancellationToken boundedToken,
        CancellationToken cancellationToken)
    {
        if (server.Settings.UserName is null)
        {
            return new EmailCheckStepResponse("auth", true, null);
        }

        if (!server.HasPassword)
        {
            return new EmailCheckStepResponse("auth", false, "auth_failed");
        }

        try
        {
            await client.AuthenticateAsync(server.Settings.UserName, server.Password ?? string.Empty, boundedToken);
            return new EmailCheckStepResponse("auth", true, null);
        }
        catch (Exception exception) when (exception is AuthenticationException or SmtpCommandException or SaslException)
        {
            return new EmailCheckStepResponse("auth", false, "auth_failed");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new EmailCheckStepResponse("auth", false, "timeout");
        }
    }

    private static async Task TryQuitAsync(SmtpClient client, CancellationToken cancellationToken)
    {
        try
        {
            await client.DisconnectAsync(quit: true, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or SocketException or ProtocolException or OperationCanceledException)
        {
            // The check already has its answer; a failed quit does not change it.
        }
    }

    [LoggerMessage(EventId = 2421, Level = LogLevel.Information, Message = "SMTP check step {Step} failed ({Code}).")]
    private static partial void LogStep(ILogger logger, string step, string code);
}
