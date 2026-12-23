namespace Dif.Common.AiHarness.Web;

/// <summary>
/// The tenant the screens work on, as the host knows it. The package never selects a tenant itself: the host (for example Compta.AI over its
/// company context) supplies it, notifies its changes and builds the URLs of its own pages.
/// </summary>
public interface IAiWebHost
{
    /// <summary>The selected tenant, or null when none is selected.</summary>
    AiWebTenant? CurrentTenant { get; }

    /// <summary>Raised when the selected tenant or the caller's right on it changes.</summary>
    event Action? TenantChanged;

    /// <summary>The host page of the caller's own connections (the assistant account page).</summary>
    string ConnectionsUrl { get; }

    /// <summary>The host page of the tenant AI policy.</summary>
    string PolicyUrl(Guid tenantId);

    /// <summary>The host page that confirms one action (the deep link sent to an external client).</summary>
    string ConfirmationUrl(Guid tenantId, Guid actionId);

    /// <summary>
    /// The display names of the current members of a tenant, by user identifier (the one <c>IAiHostContext.ResolveUserIdAsync</c> gives). The action log
    /// of the administrator shows them. Optional: a host that supplies none, or a member that is not in the answer, shows the start of the identifier.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> ListMemberNamesAsync(Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
}

/// <summary>The selected tenant: its identifier, its display name and whether the caller administers it (policy links are shown then).</summary>
/// <param name="Id">The tenant identifier.</param>
/// <param name="Name">The name shown in the screens.</param>
/// <param name="CanAdminister">True when the caller is the administrator of the tenant.</param>
public sealed record AiWebTenant(Guid Id, string Name, bool CanAdminister);
