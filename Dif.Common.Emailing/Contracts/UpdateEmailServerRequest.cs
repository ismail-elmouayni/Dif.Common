namespace Dif.Common.Emailing.Contracts;

/// <summary>
/// The full proposed SMTP configuration. An omitted <see cref="Password"/> keeps the stored one; <see cref="ClearCredentials"/>
/// removes user name and password. The password is write-only and is never printed.
/// </summary>
public sealed record UpdateEmailServerRequest(
    string Host,
    int Port,
    string SecureSocket,
    string? UserName,
    string? Password,
    bool ClearCredentials,
    string FromAddress,
    string PublicBaseUrl)
{
    public override string ToString() =>
        $"UpdateEmailServerRequest {{ Host = {Host}, Port = {Port}, SecureSocket = {SecureSocket}, UserName = {(UserName is null ? "<absent>" : "<present>")}, Password = {(Password is null ? "<absent>" : "<redacted>")}, ClearCredentials = {ClearCredentials}, FromAddress = <redacted>, PublicBaseUrl = <redacted> }}";
}
