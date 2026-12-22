using Dif.Common.AiHarness.Application.Ports;

namespace Dif.Common.AiHarness.Testing.Host;

/// <summary>Fixed screen addresses for tests.</summary>
public sealed class FakeAiScreenUrls : IAiScreenUrls
{
    public string ConfirmationPage(Guid tenantId, Guid actionId) => $"/tenants/{tenantId}/ai/actions/{actionId}/confirm";

    public string TenantPolicyPage(Guid tenantId) => $"/tenants/{tenantId}/ai-policy";

    public string TenantMembersPage(Guid tenantId) => $"/tenants/{tenantId}/members";

    public string AccountAssistantPage() => "/account/ai";
}
