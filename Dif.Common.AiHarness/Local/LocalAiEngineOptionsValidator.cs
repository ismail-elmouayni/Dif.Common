using System.Net;
using System.Net.Sockets;

namespace Dif.Common.AiHarness.Local;

/// <summary>
/// Startup rules of the engine endpoint. Nothing is checked while the local assistant is disabled, so a default host needs no engine and no
/// credential. When enabled, the endpoint must be an absolute http or https URI, the credential must be set, and cleartext http is accepted only
/// towards a loopback, private (RFC 1918), link-local or unique-local address, a single-label service name (for example <c>local-ai</c>) or a
/// <c>*.internal</c> name. Any other host must use https.
/// </summary>
public static class LocalAiEngineOptionsValidator
{
    public static IReadOnlyList<string> Validate(LocalAiEngineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var errors = new List<string>();
        if (!options.Enabled)
        {
            return errors;
        }

        if (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            errors.Add("Ai:Local:Endpoint must be an absolute http or https URI when Ai:Local:Enabled is true.");
        }
        else if (uri.Scheme == Uri.UriSchemeHttp && !IsInternalHost(uri.DnsSafeHost))
        {
            errors.Add("Ai:Local:Endpoint over cleartext http is accepted only towards a loopback, private, link-local or internal service name; use https for another host.");
        }

        if (string.IsNullOrWhiteSpace(options.ServiceCredential))
        {
            errors.Add("Ai:Local:ServiceCredential is required when Ai:Local:Enabled is true (platform secret, never in appsettings).");
        }

        if (options.TimeoutSeconds < 1)
        {
            errors.Add("Ai:Local:TimeoutSeconds must be at least 1.");
        }

        return errors;
    }

    /// <summary>True for the hosts where cleartext http stays on a trusted network: loopback, RFC 1918, link-local, unique-local IPv6, a single-label service name, or <c>*.internal</c>.</summary>
    public static bool IsInternalHost(string host)
    {
        var name = host.Trim('[', ']');
        if (name.Length == 0)
        {
            return false;
        }

        if (name.EndsWith(".internal", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IPAddress.TryParse(name, out var address))
        {
            return IPAddress.IsLoopback(address) || IsPrivateAddress(address);
        }

        return !name.Contains('.', StringComparison.Ordinal);
    }

    private static bool IsPrivateAddress(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return bytes[0] == 10
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168)
                || (bytes[0] == 169 && bytes[1] == 254);
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return (bytes[0] & 0xFE) == 0xFC || (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80);
        }

        return false;
    }
}
