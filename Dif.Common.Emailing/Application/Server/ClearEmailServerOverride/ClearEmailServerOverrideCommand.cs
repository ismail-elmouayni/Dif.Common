namespace Dif.Common.Emailing.Application.Server.ClearEmailServerOverride;

using Dif.Common.UseCaseHandling.Handlers;

public sealed record ClearEmailServerOverrideCommand : ICommand
{
    public string CommandType => nameof(ClearEmailServerOverrideCommand);
}
