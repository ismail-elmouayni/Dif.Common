namespace Dif.Common.Emailing.Application.Server.UpdateEmailServer;

using Dif.Common.ResultExtensions;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

/// <summary>
/// Validates the whole proposed configuration before anything is stored, so a refused change leaves the previous configuration active.
/// The password is encrypted with the emailing purpose; it is never returned, logged or copied from the appsettings baseline.
/// </summary>
public sealed class UpdateEmailServerCommandHandler(
    IEmailServerOverrideStore store,
    IEmailServerSettingsProvider provider,
    IEmailServerPolicy policy,
    IEmailSecretProtector protector,
    IEmailingEnvironment environment,
    IEmailingCaller caller,
    TimeProvider clock,
    ILogger<UpdateEmailServerCommandHandler> logger) : ICommandHandler<UpdateEmailServerCommand, EmailServerResponse>
{
    public async Task<Result<EmailServerResponse>> HandleAsync(UpdateEmailServerCommand command, CancellationToken cancellationToken)
    {
        var subject = caller.Subject ?? "unknown";
        if (!Enum.TryParse<SmtpSecurity>(command.SecureSocket, ignoreCase: true, out var security))
        {
            EmailingLog.Operation(logger, "server.update", subject, "invalid");
            return ResultExtensions.Failure<EmailServerResponse>(new ValidationError("The transport security is not supported.", "SecureSocket"));
        }

        var settings = EmailServerSettings.Create(
            command.Host,
            command.Port,
            security,
            command.ClearCredentials ? null : command.UserName,
            command.FromAddress,
            command.PublicBaseUrl,
            environment.IsDevelopment);
        if (settings.IsFailed)
        {
            EmailingLog.Operation(logger, "server.update", subject, "invalid");
            return EmailingFailures.Fail<EmailServerResponse>(settings.Errors);
        }

        var allowed = await policy.ValidateHostAsync(settings.Value.Host, cancellationToken);
        if (allowed.IsFailed)
        {
            EmailingLog.Operation(logger, "server.update", subject, "host_not_allowed");
            return EmailingFailures.Fail<EmailServerResponse>(allowed.Errors);
        }

        var existing = await store.GetAsync(cancellationToken);
        if (existing.IsFailed)
        {
            return EmailingFailures.Fail<EmailServerResponse>(existing.Errors);
        }

        var resolved = ResolveProtectedPassword(command, settings.Value, existing.Value);
        if (resolved.IsFailed)
        {
            EmailingLog.Operation(logger, "server.update", subject, EmailingErrors.CodeOf(resolved.Errors[0]) ?? "password_refused");
            return EmailingFailures.Fail<EmailServerResponse>(resolved.Errors);
        }

        var protectedPassword = resolved.Value;
        var record = new EmailServerOverrideRecord(settings.Value, protectedPassword, clock.GetUtcNow(), subject);
        var saved = await store.SaveAsync(record, cancellationToken);
        if (saved.IsFailed)
        {
            EmailingLog.Operation(logger, "server.update", subject, "persist_failed");
            return EmailingFailures.Fail<EmailServerResponse>(saved.Errors);
        }

        var effective = await provider.GetAsync(cancellationToken);
        if (effective.IsFailed)
        {
            return EmailingFailures.Fail<EmailServerResponse>(effective.Errors);
        }

        ServerSaved(subject, command, protectedPassword);
        return ResultExtensions.Success(EmailingMappings.ToResponse(effective.Value));
    }

    /// <summary>
    /// A stored password is reused only while the host and user name stay the same: a password typed for one server must not be
    /// sent to another one, so a change of either value needs the password again.
    /// </summary>
    private Result<string?> ResolveProtectedPassword(UpdateEmailServerCommand command, EmailServerSettings settings, EmailServerOverrideRecord? existing)
    {
        if (command.ClearCredentials || settings.UserName is null)
        {
            return Result.Ok<string?>(null);
        }

        if (!string.IsNullOrEmpty(command.Password))
        {
            var envelope = protector.Protect(command.Password, EmailSecretPurposes.SmtpPassword);
            return envelope.IsFailed ? Result.Fail<string?>(envelope.Errors) : Result.Ok<string?>(envelope.Value);
        }

        var sameServer = existing is not null
            && string.Equals(existing.Settings.Host, settings.Host, StringComparison.OrdinalIgnoreCase)
            && string.Equals(existing.Settings.UserName, settings.UserName, StringComparison.Ordinal);
        if (existing is null || !sameServer)
        {
            return Result.Fail<string?>(EmailingErrors.Problem(
                EmailingErrors.PasswordRequired,
                "Enter the SMTP password again when the host or the user name changes.",
                "Password"));
        }

        return Result.Ok(existing.ProtectedPassword);
    }

    private void ServerSaved(string subject, UpdateEmailServerCommand command, string? protectedPassword)
    {
        var change = !string.IsNullOrEmpty(command.Password) ? "replaced" : protectedPassword is null ? "absent" : "kept";
        EmailingLog.ServerSaved(logger, subject, change);
    }
}
