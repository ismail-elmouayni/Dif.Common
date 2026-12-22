using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Testing.Host;
using Dif.Common.AiHarness.Testing.Stores;
using Dif.Common.UseCaseHandling.Transactions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.TestHost;

/// <summary>The host ports of the test host: in-memory stores, the host fakes and the request-scoped execution context.</summary>
public static class TestHostServices
{
    public static IServiceCollection AddTestHostPorts(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);

        services.AddSingleton<FakeAiMembership>();
        services.AddSingleton<IAiMembership>(sp => sp.GetRequiredService<FakeAiMembership>());
        services.AddSingleton<FakeAiTenantDirectory>();
        services.AddSingleton<IAiTenantDirectory>(sp => sp.GetRequiredService<FakeAiTenantDirectory>());
        services.AddSingleton<IAiScreenUrls, FakeAiScreenUrls>();
        services.AddSingleton<IAiSecretProtector, InMemoryAiSecretProtector>();
        services.AddSingleton<IAiMcpAuthorizationServer>(sp => new InMemoryAiMcpAuthorizationServer(sp.GetRequiredService<TimeProvider>()));

        services.AddSingleton<InMemoryAiConnectionStore>();
        services.AddSingleton<IAiConnectionStore>(sp => sp.GetRequiredService<InMemoryAiConnectionStore>());
        services.AddSingleton<InMemoryAiConversationStore>();
        services.AddSingleton<IAiConversationStore>(sp => sp.GetRequiredService<InMemoryAiConversationStore>());
        services.AddSingleton<InMemoryAiActionStore>();
        services.AddSingleton<IAiActionStore>(sp => sp.GetRequiredService<InMemoryAiActionStore>());
        services.AddSingleton<InMemoryAiPolicyStore>();
        services.AddSingleton<IAiPolicyStore>(sp => sp.GetRequiredService<InMemoryAiPolicyStore>());
        services.AddSingleton<InMemoryAiMcpConnectionStore>();
        services.AddSingleton<IAiMcpConnectionStore>(sp => sp.GetRequiredService<InMemoryAiMcpConnectionStore>());
        services.AddSingleton<InMemoryAiAuditStore>();
        services.AddSingleton<IAiAuditStore>(sp => sp.GetRequiredService<InMemoryAiAuditStore>());

        services.AddSingleton<InMemoryAiUnitOfWork>();
        services.AddSingleton<IUnitOfWork>(sp => sp.GetRequiredService<InMemoryAiUnitOfWork>());
        services.AddScoped<IAiHostContext, TestHostContext>();
        return services;
    }
}
