namespace Dif.Common.Emailing.Application.Server.CheckEmailServer;

using Dif.Common.ResultExtensions;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

/// <summary>The probe runs under a 10-second bound linked to the caller's cancellation.</summary>
public sealed class CheckEmailServerCommandHandler(
    IEmailServerSettingsProvider provider,
    IEmailServerPolicy policy,
    IEmailServerProbe probe,
    IEmailingCaller caller,
    ILogger<CheckEmailServerCommandHandler> logger) : ICommandHandler<CheckEmailServerCommand, EmailServerCheckResponse>
{
    public static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(10);

    public const string NotAllowedCode = "not_allowed";

    public async Task<Result<EmailServerCheckResponse>> HandleAsync(CheckEmailServerCommand command, CancellationToken cancellationToken)
    {
        var started = TimeProvider.System.GetTimestamp();
        var effective = await provider.GetAsync(cancellationToken);
        if (effective.IsFailed)
        {
            return EmailingFailures.Fail<EmailServerCheckResponse>(effective.Errors);
        }

        var allowed = await policy.ValidateHostAsync(effective.Value.Settings.Host, cancellationToken);
        if (allowed.IsFailed)
        {
            EmailingLog.Operation(logger, "server.check", Subject(), "host_not_allowed");
            return ResultExtensions.Success(Report([new("host", false, NotAllowedCode)], started));
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CheckTimeout);
        try
        {
            var steps = await probe.CheckAsync(effective.Value, timeout.Token);
            EmailingLog.Operation(logger, "server.check", Subject(), steps.All(IsPassing) ? "ok" : "failed");
            return ResultExtensions.Success(Report(steps, started));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ResultExtensions.Success(Report([new("connect", false, "timeout")], started));
        }
    }

    private string Subject() => caller.Subject ?? "unknown";

    /// <summary>A skipped step (TLS on a plain socket) does not make the check fail.</summary>
    private static bool IsPassing(EmailCheckStepResponse step) => step.Ok || step.Skipped;

    private static EmailServerCheckResponse Report(IReadOnlyList<EmailCheckStepResponse> steps, long started)
    {
        var elapsed = TimeProvider.System.GetElapsedTime(started);
        return new EmailServerCheckResponse(steps.All(IsPassing), steps, (long)elapsed.TotalMilliseconds);
    }
}
