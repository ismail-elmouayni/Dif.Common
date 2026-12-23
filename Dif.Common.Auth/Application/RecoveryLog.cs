namespace Dif.Common.Auth.Application;

using Microsoft.Extensions.Logging;

/// <summary>
/// Sanitized operational events for recovery. Arguments are outcome codes and the user id only (when known): never an address, token,
/// link, rendered content or exception message.
/// </summary>
internal static partial class RecoveryLog
{
    [LoggerMessage(EventId = 2101, Level = LogLevel.Information, Message = "Password recovery outcome {Outcome} for user {UserId}.")]
    public static partial void Outcome(ILogger logger, string outcome, string userId);

    [LoggerMessage(EventId = 2102, Level = LogLevel.Warning, Message = "Password recovery email not delivered ({Reason}) for user {UserId}.")]
    public static partial void DeliveryFailed(ILogger logger, string reason, string userId);

    [LoggerMessage(EventId = 2103, Level = LogLevel.Warning, Message = "Password change notification not delivered ({Reason}).")]
    public static partial void NotificationFailed(ILogger logger, string reason);

    [LoggerMessage(EventId = 2104, Level = LogLevel.Information, Message = "Password reset outcome {Outcome}.")]
    public static partial void ResetOutcome(ILogger logger, string outcome);
}
