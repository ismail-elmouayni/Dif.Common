namespace Dif.Common.Emailing.Application.Server.GetEmailServer;

using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;

public sealed record GetEmailServerQuery : IQuery<EmailServerResponse>;
