using Dif.Common.AiHarness.Client.Texts;

namespace Dif.Common.AiHarness.Client;

/// <summary>
/// Settings of the harness client. The host sets the tenant route segment when its routes differ from the default (the harness maps
/// <c>/{segment}/{tenantId}/ai/...</c>), and the texts it adds or replaces.
/// </summary>
public sealed class AiHarnessClientOptions
{
    /// <summary>The first segment of the tenant routes. The default is <c>companies</c>.</summary>
    public string TenantSegment { get; set; } = "companies";

    /// <summary>How long a chat turn may take on the client. The server bounds a turn to 60 s and the client waits a little longer.</summary>
    public TimeSpan TurnTimeout { get; set; } = TimeSpan.FromSeconds(70);

    /// <summary>The texts of the screens: French by default, English in the package, host resources consulted first.</summary>
    public AiClientTextOptions Texts { get; } = new();
}
