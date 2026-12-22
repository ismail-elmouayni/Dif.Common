using Dif.Common.AiHarness.Web;

namespace Dif.Common.AiHarness.TestHost.Screens;

/// <summary>
/// The host page map of the test host: the screens take their tenant from here and build their links through these URLs. The tenant is none here:
/// the screens render their no-tenant states.
/// </summary>
public sealed class TestAiWebHost : IAiWebHost
{
    public AiWebTenant? CurrentTenant => null;

    public event Action? TenantChanged
    {
        add { }
        remove { }
    }

    public string ConnectionsUrl => "/screens/connections";

    public string PolicyUrl(Guid tenantId) => $"/screens/tenants/{tenantId:D}/policy";

    public string ConfirmationUrl(Guid tenantId, Guid actionId) => $"/screens/tenants/{tenantId:D}/actions/{actionId:D}/confirm";
}
