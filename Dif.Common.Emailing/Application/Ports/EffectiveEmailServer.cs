namespace Dif.Common.Emailing.Application;

using Dif.Common.Emailing.Domain;

/// <summary>Where the effective SMTP configuration came from.</summary>
public enum EmailServerSource
{
    Baseline,
    Override,
}

/// <summary>
/// The configuration used for checks and sends, including the password. Only the sender reads <see cref="Password"/>; it is never
/// mapped to a response or printed.
/// </summary>
public sealed record EffectiveEmailServer(
    EmailServerSettings Settings,
    string? Password,
    EmailServerSource Source,
    DateTimeOffset? OverrideUpdatedAt = null,
    string? OverrideUpdatedBy = null,
    DateTimeOffset? OverrideExpiresAt = null)
{
    public bool HasPassword => !string.IsNullOrEmpty(Password);

    public override string ToString() =>
        $"EffectiveEmailServer {{ Host = {Settings.Host}, Port = {Settings.Port}, Source = {Source}, Password = {(HasPassword ? "<redacted>" : "<absent>")} }}";
}
