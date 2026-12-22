namespace Dif.Common.AiHarness.Domain.Enums;

/// <summary>State of a personal provider connection, as last verified by the connection test.</summary>
public enum AiConnectionStatus
{
    NotConfigured,
    Connecting,
    Connected,
    Revoked,
    ModelUnavailable,
    ProviderError,
}
