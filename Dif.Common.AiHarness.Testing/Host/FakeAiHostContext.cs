using Dif.Common.AiHarness.Application.Ports;

namespace Dif.Common.AiHarness.Testing.Host;

/// <summary>A fixed host context: one user, one established tenant and fixed rights. Tests change its properties to arrange a scenario.</summary>
public sealed class FakeAiHostContext : IAiHostContext
{
    public FakeAiHostContext(Guid userId, Guid? tenantId)
    {
        UserId = userId;
        TenantId = tenantId;
    }

    public Guid UserId { get; set; }

    public string IdentitySubject { get; set; } = "subject-1";

    public Guid? TenantId { get; set; }

    public AiMemberRights Rights { get; set; } = new(CanRead: true, CanWrite: true, IsImpersonating: false);

    public Task<AiCurrentUser?> GetCurrentUserAsync(CancellationToken cancellationToken) =>
        Task.FromResult<AiCurrentUser?>(new AiCurrentUser(IdentitySubject, "user@example.test"));

    public Task<Guid> ResolveUserIdAsync(CancellationToken cancellationToken) => Task.FromResult(UserId);

    public Task<bool> EstablishTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        TenantId = tenantId;
        return Task.FromResult(true);
    }

    public Task<AiMemberRights> GetRightsAsync(CancellationToken cancellationToken) => Task.FromResult(Rights);
}
