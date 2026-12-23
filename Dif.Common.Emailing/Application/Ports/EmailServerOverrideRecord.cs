namespace Dif.Common.Emailing.Application;

using Dif.Common.Emailing.Domain;

/// <summary>The persisted override. <see cref="ProtectedPassword"/> is the encrypted envelope and is never exposed.</summary>
public sealed record EmailServerOverrideRecord(
    EmailServerSettings Settings,
    string? ProtectedPassword,
    DateTimeOffset UpdatedAt,
    string UpdatedBySubject)
{
    public override string ToString() =>
        $"EmailServerOverrideRecord {{ Host = {Settings.Host}, Port = {Settings.Port}, ProtectedPassword = {(ProtectedPassword is null ? "<absent>" : "<redacted>")}, UpdatedAt = {UpdatedAt:O} }}";
}
