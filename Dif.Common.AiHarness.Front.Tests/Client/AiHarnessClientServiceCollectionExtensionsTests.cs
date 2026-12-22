using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.Session;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Front.Tests.Texts;

namespace Dif.Common.AiHarness.Front.Tests.Client;

/// <summary>The host registration of the client: the client, the texts and the panel state resolve, and the host options reach them.</summary>
public sealed class AiHarnessClientServiceCollectionExtensionsTests
{
    private readonly AiHarnessClientFixture _fixture = new();

    [Fact]
    public void AddAiHarnessClient_WhenRegistered_ShouldResolveTheClientTextsAndSession()
    {
        var provider = _fixture.CreateClient().ResolveFromRegistrationProvider();

        Assert.Multiple(
            () => Assert.IsType<AiHarnessClient>(provider.GetService(typeof(IAiHarnessClient))),
            () => Assert.IsType<AiTexts>(provider.GetService(typeof(IAiTexts))),
            () => Assert.IsType<AiChatSession>(provider.GetService(typeof(AiChatSession))));
    }

    [Fact]
    public void AddAiHarnessClient_WhenHostAddsAResource_ShouldUseTheHostResourceFirst()
    {
        var texts = _fixture.CreateClient().ResolveTexts(options => options.Texts.AddResources(AiTextsFixture.HostResources));

        Assert.Equal(AiTextsFixture.HostCloseText, texts.Get("common.close", System.Globalization.CultureInfo.GetCultureInfo("fr")));
    }
}
