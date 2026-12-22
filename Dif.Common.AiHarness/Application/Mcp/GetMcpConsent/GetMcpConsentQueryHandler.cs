using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp.GetMcpConsent;

public sealed class GetMcpConsentQueryHandler(AiMcpConsentFlow flow) : IQueryHandler<GetMcpConsentQuery, McpConsentView>
{
    public async Task<Result<McpConsentView>> HandleAsync(GetMcpConsentQuery query, CancellationToken cancellationToken)
    {
        var view = await flow.ViewAsync(query.ClientId, query.IdentitySubject, query.RequestedScopes, cancellationToken);
        return view is null
            ? Result.Fail<McpConsentView>(new NotFoundError("The client is unknown.", "McpClient", query.ClientId))
            : Result.Ok(view);
    }
}
