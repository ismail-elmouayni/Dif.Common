namespace Dif.Common.Auth.Application;

/// <summary>
/// Limits recovery emails per normalized address. The key is hashed in Infrastructure, so the address is never stored in clear, and the
/// same answer comes back for existing and unknown addresses.
/// </summary>
public interface IRecoveryThrottle
{
    /// <summary>True when one more recovery email may be sent for this address now.</summary>
    bool TryAcquire(string normalizedEmail);
}
