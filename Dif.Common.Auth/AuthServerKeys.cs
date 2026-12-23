namespace Dif.Common.Auth;

using System.Security.Cryptography.X509Certificates;

/// <summary>The keys of the authorization server. There is no default, so a host never loses its sessions at a restart without having chosen it.</summary>
public sealed class AuthServerKeys
{
    internal X509Certificate2? Signing { get; private set; }

    internal X509Certificate2? Encryption { get; private set; }

    internal bool IsChosen { get; private set; }

    /// <summary>Persistent keys: tokens stay valid after a restart.</summary>
    public void Use(X509Certificate2 signing, X509Certificate2 encryption)
    {
        ArgumentNullException.ThrowIfNull(signing);
        ArgumentNullException.ThrowIfNull(encryption);
        Signing = signing;
        Encryption = encryption;
        IsChosen = true;
    }

    /// <summary>Keys created at start and kept in memory: every token ends when the host stops.</summary>
    public void UseTemporary()
    {
        Signing = null;
        Encryption = null;
        IsChosen = true;
    }
}
