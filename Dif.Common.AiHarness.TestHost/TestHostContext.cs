using System.Security.Claims;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Mcp;
using Dif.Common.AiHarness.Testing.Host;
using Microsoft.AspNetCore.Http;

namespace Dif.Common.AiHarness.TestHost;

/// <summary>
/// The host execution context of the test host: the user comes from the authenticated principal, the tenant is the one the request establishes after
/// a membership check, and the rights are the membership's rights. Nothing here is read from a tool argument.
/// </summary>
public sealed class TestHostContext(IHttpContextAccessor httpContext, FakeAiMembership membership) : IAiHostContext
{
    private Guid? _tenantId;

    public Guid? TenantId => _tenantId;

    public Task<AiCurrentUser?> GetCurrentUserAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Subject is null ? null : new AiCurrentUser(Subject, null));

    public Task<Guid> ResolveUserIdAsync(CancellationToken cancellationToken) =>
        Subject is not null && Guid.TryParse(Subject, out var userId)
            ? Task.FromResult(userId)
            : throw new UnauthorizedAccessException("No authenticated test user.");

    public async Task<bool> EstablishTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (Subject is null || await membership.FindActiveMemberRightsAsync(Subject, tenantId, cancellationToken) is null)
        {
            return false;
        }

        _tenantId = tenantId;
        return true;
    }

    public async Task<AiMemberRights> GetRightsAsync(CancellationToken cancellationToken)
    {
        if (Subject is null || _tenantId is null)
        {
            return AiMemberRights.None;
        }

        return await membership.FindActiveMemberRightsAsync(Subject, _tenantId.Value, cancellationToken) ?? AiMemberRights.None;
    }

    private string? Subject
    {
        get
        {
            var principal = httpContext.HttpContext?.User;
            return principal?.Identity?.IsAuthenticated == true ? principal.FindFirst(AiMcpClaims.Subject)?.Value : null;
        }
    }
}
