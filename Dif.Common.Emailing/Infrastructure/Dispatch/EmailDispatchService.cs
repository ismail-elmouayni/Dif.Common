namespace Dif.Common.Emailing.Infrastructure.Dispatch;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Sends the queued mail one at a time, inside the dispatch scope of the host, each under a 15-second bound. Failures are logged with the
/// template id and a sanitized reason and never reach the request that queued them.
/// </summary>
public sealed partial class EmailDispatchService(
    EmailDispatchChannel channel,
    IServiceScopeFactory scopes,
    IEmailDispatchScope dispatchScope,
    ILogger<EmailDispatchService> logger) : BackgroundService
{
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in channel.Reader.ReadAllAsync(stoppingToken))
        {
            await DispatchAsync(message, stoppingToken);
        }
    }

    internal async Task DispatchAsync(TemplatedEmail message, CancellationToken stoppingToken)
    {
        try
        {
            await dispatchScope.RunAsync(() => SendAsync(message, stoppingToken));
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            // Only a failing dispatch scope of the host reaches this point: it must not stop the queue.
            LogFailed(logger, message.TemplateId, exception.GetType().Name);
        }
    }

    private async Task<bool> SendAsync(TemplatedEmail message, CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
            using var bounded = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            bounded.CancelAfter(SendTimeout);
            var result = await sender.SendAsync(message, bounded.Token);
            if (result.IsFailed)
            {
                LogFailed(logger, message.TemplateId, EmailingErrors.CodeOf(result.Errors[0]) ?? "unknown");
            }

            return result.IsSuccess;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            LogFailed(logger, message.TemplateId, exception.GetType().Name);
            return false;
        }
    }

    [LoggerMessage(EventId = 2432, Level = LogLevel.Warning, Message = "Queued email for template {TemplateId} was not delivered ({Reason}).")]
    private static partial void LogFailed(ILogger logger, string templateId, string reason);
}
