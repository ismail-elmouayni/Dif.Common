namespace Dif.Common.AiHarness.Application.Ports;

/// <summary>The authenticated person of the current request, as the identity system of the host knows them.</summary>
public sealed record AiCurrentUser(string IdentitySubject, string? Email);

/// <summary>The rights of a member on the established tenant. The executor refuses a capability whose required right is missing.</summary>
public readonly record struct AiMemberRights(bool CanRead, bool CanWrite, bool IsImpersonating)
{
    public static AiMemberRights None { get; } = new(false, false, false);
}

/// <summary>A tenant the caller can reach: its identifier, its display name and whether the caller administers it.</summary>
public sealed record AiTenantSummary(Guid TenantId, string Name, bool CanAdministrate);

/// <summary>
/// The host's execution context: who is calling, which tenant is established for the request and what the caller may do there. The tenant of a
/// capability call always comes from here, never from a tool argument.
/// </summary>
public interface IAiHostContext
{
    /// <summary>The authenticated person, or null when the request is anonymous.</summary>
    Task<AiCurrentUser?> GetCurrentUserAsync(CancellationToken cancellationToken);

    /// <summary>The identifier of the calling user in the host's own data, provisioned on first use when the host supports it.</summary>
    Task<Guid> ResolveUserIdAsync(CancellationToken cancellationToken);

    /// <summary>The tenant established for this request, or null when none is.</summary>
    Guid? TenantId { get; }

    /// <summary>Establishes the tenant of this request when the caller may use it. Returns false otherwise.</summary>
    Task<bool> EstablishTenantAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>The rights of the caller on the established tenant.</summary>
    Task<AiMemberRights> GetRightsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Membership checks by identity subject, used where no HTTP request context exists (MCP middleware, token guard, consent). A person whose account is
/// disabled is not an active member.
/// </summary>
public interface IAiMembership
{
    /// <summary>The rights of the subject in the tenant when it is an active member of an enabled account; null otherwise.</summary>
    Task<AiMemberRights?> FindActiveMemberRightsAsync(string identitySubject, Guid tenantId, CancellationToken cancellationToken);
}

/// <summary>The tenants of a subject and their display names, used by the consent choice and the connection lists.</summary>
public interface IAiTenantDirectory
{
    Task<IReadOnlyList<AiTenantSummary>> ListAccessibleTenantsAsync(string identitySubject, CancellationToken cancellationToken);

    /// <summary>The display name of a tenant, or null when it does not exist.</summary>
    Task<string?> FindTenantNameAsync(Guid tenantId, CancellationToken cancellationToken);
}

/// <summary>Absolute or relative URLs of the host screens the harness links to (refusals, confirmations, policy).</summary>
public interface IAiScreenUrls
{
    string ConfirmationPage(Guid tenantId, Guid actionId);

    string TenantPolicyPage(Guid tenantId);

    string TenantMembersPage(Guid tenantId);

    string AccountAssistantPage();
}

/// <summary>
/// Protects and recovers an API key with the host's data protection. The purpose is fixed by the package (<see cref="AiSecretPurposes.ApiKey"/>) and
/// bound by the host implementation as associated data.
/// </summary>
public interface IAiSecretProtector
{
    string Protect(string plaintext);

    /// <summary>Recovers the plaintext. Throws <see cref="AiSecretUnreadableException"/> when the ciphertext cannot be read (rotated or foreign key).</summary>
    string Unprotect(string ciphertext);
}

/// <summary>A stored secret that the host protection cannot read any more. The caller asks the user to enter the key again.</summary>
public sealed class AiSecretUnreadableException(string? message = null) : Exception(message ?? "The stored secret cannot be read.");

/// <summary>Purposes of the secrets the package protects.</summary>
public static class AiSecretPurposes
{
    public const string ApiKey = "Dif.Common.AiHarness.ApiKey";
}
