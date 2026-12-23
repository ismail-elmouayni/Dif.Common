namespace Dif.Common.Emailing.Application.Server.CheckEmailServer;

using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;

/// <summary>Connect, TLS and authentication only. Changes no state and sends no mail.</summary>
public sealed record CheckEmailServerCommand : ICommand
{
    public string CommandType => nameof(CheckEmailServerCommand);
}
