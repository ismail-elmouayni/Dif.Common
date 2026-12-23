namespace Dif.Common.Emailing.Application.Server.GetEmailServer;

using Dif.Common.ResultExtensions;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.Emailing.Contracts;
using FluentResults;

public sealed class GetEmailServerQueryHandler(IEmailServerSettingsProvider provider) : IQueryHandler<GetEmailServerQuery, EmailServerResponse>
{
    public async Task<Result<EmailServerResponse>> HandleAsync(GetEmailServerQuery query, CancellationToken cancellationToken)
    {
        var effective = await provider.GetAsync(cancellationToken);
        return effective.IsFailed
            ? EmailingFailures.Fail<EmailServerResponse>(effective.Errors)
            : ResultExtensions.Success(EmailingMappings.ToResponse(effective.Value));
    }
}
