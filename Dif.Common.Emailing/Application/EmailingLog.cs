namespace Dif.Common.Emailing.Application;

using Microsoft.Extensions.Logging;

/// <summary>
/// Audit lines for the test-only emailing API: who (subject), which operation, the outcome and the template id or version. Never an
/// address, a credential, a rendered body or a context value.
/// </summary>
internal static partial class EmailingLog
{
    [LoggerMessage(EventId = 2201, Level = LogLevel.Information, Message = "Emailing {Operation} by {Subject}: {Outcome}.")]
    public static partial void Operation(ILogger logger, string operation, string subject, string outcome);

    [LoggerMessage(EventId = 2202, Level = LogLevel.Information, Message = "Emailing template {TemplateId} updated to version {Version} by {Subject}.")]
    public static partial void TemplateUpdated(ILogger logger, string templateId, int version, string subject);

    [LoggerMessage(EventId = 2203, Level = LogLevel.Information, Message = "Emailing SMTP override saved by {Subject} (password {PasswordChange}).")]
    public static partial void ServerSaved(ILogger logger, string subject, string passwordChange);
}
