namespace Dif.Common.Emailing.Application.Server.SendTestEmail;

using Dif.Common.UseCaseHandling.Handlers;

/// <summary>One synthetic message to an approved recipient. The recipient is never printed.</summary>
public sealed record SendTestEmailCommand(string To, string? TemplateId) : ICommand
{
    public string CommandType => nameof(SendTestEmailCommand);

    public override string ToString() => $"SendTestEmailCommand {{ To = <redacted>, TemplateId = {TemplateId ?? "<default>"} }}";
}
