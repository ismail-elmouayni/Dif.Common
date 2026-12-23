namespace Dif.Common.Emailing.Application.Server.ClearEmailServerOverride;

using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;
using Microsoft.Extensions.Logging;

/// <summary>Removes the persisted override. The effective configuration falls back to the appsettings baseline.</summary>
public sealed class ClearEmailServerOverrideCommandHandler(
    IEmailServerOverrideStore store,
    IEmailingCaller caller,
    ILogger<ClearEmailServerOverrideCommandHandler> logger) : ICommandHandler<ClearEmailServerOverrideCommand>
{
    public async Task<Result> HandleAsync(ClearEmailServerOverrideCommand command, CancellationToken cancellationToken)
    {
        var subject = caller.Subject ?? "unknown";
        var deleted = await store.DeleteAsync(cancellationToken);
        EmailingLog.Operation(logger, "server.override.clear", subject, deleted.IsSuccess ? "ok" : "persist_failed");
        return deleted.IsFailed ? EmailingFailures.Fail(deleted.Errors) : Result.Ok();
    }
}
