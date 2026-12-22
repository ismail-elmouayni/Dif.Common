using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.Tests.Providers;

/// <summary>A provider added by a host through the extension point is registered as an adapter, with no change to the package.</summary>
public sealed class CustomProviderRegistrationTests
{
    private readonly AiHarnessOptions _options = new();

    [Fact]
    public void Add_WhenHostProviderIsDeclared_ShouldRegisterItsAdapterAndDescriptor_AC3_3()
    {
        _options.Providers.Add<HostProviderAdapter>(new AiProviderDescriptor(HostProviderAdapter.Id, "Host model", AiProviderAuthMode.UserApiKey));
        var services = new ServiceCollection();

        var registration = Assert.Single(_options.Providers.Items);
        registration.RegisterAdapter(services);
        using var provider = services.BuildServiceProvider();
        var adapter = provider.GetRequiredService<IAiProviderAdapter>();

        Assert.Multiple(
            () => Assert.Equal(HostProviderAdapter.Id, registration.Descriptor.Id),
            () => Assert.Equal(HostProviderAdapter.Id, adapter.Provider));
    }

    [Fact]
    public async Task CompleteAsync_WhenHostProviderAnswers_ShouldReturnItsAnswerThroughTheSameContract_AC3_3()
    {
        var adapter = new HostProviderAdapter();

        var response = await adapter.CompleteAsync(null, new AiChatRequest("host-model-1", "prompt", [], [], 16), CancellationToken.None);

        Assert.Equal("Answer from the host provider.", Assert.IsType<AiTextPart>(Assert.Single(response.Parts)).Text);
    }
}
