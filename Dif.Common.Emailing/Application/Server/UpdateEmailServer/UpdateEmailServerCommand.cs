namespace Dif.Common.Emailing.Application.Server.UpdateEmailServer;

using Dif.Common.UseCaseHandling.Handlers;

/// <summary>
/// The full proposed SMTP configuration. The password is write-only: an omitted password keeps the stored one, <see cref="ClearCredentials"/>
/// removes user and password. <see cref="ToString"/> never prints the password, the addresses or the user name.
/// </summary>
public sealed record UpdateEmailServerCommand(
    string Host,
    int Port,
    string SecureSocket,
    string? UserName,
    string? Password,
    bool ClearCredentials,
    string FromAddress,
    string PublicBaseUrl) : ICommand
{
    public string CommandType => nameof(UpdateEmailServerCommand);

    public override string ToString() =>
        $"UpdateEmailServerCommand {{ Host = {Host}, Port = {Port}, SecureSocket = {SecureSocket}, UserName = {(UserName is null ? "<absent>" : "<present>")}, Password = {(Password is null ? "<absent>" : "<redacted>")}, ClearCredentials = {ClearCredentials}, FromAddress = <redacted>, PublicBaseUrl = <redacted> }}";
}
