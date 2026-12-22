using Dif.Common.AiHarness.Web;
using Microsoft.AspNetCore.Components;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiWebServiceCollectionTests
{
    private readonly AiWebRegistrationFixture _registration = new();

    [Fact]
    public void AddAiHarnessWeb_WhenConfigured_ShouldRegisterTheOptionsAndTheViewModelSettings()
    {
        RenderFragment<AiPageHeaderModel> header = _ => builder => { };

        var registered = _registration.Register(options =>
        {
            options.PageHeader = header;
            options.ViewModel.LocalProviderId = "LocalCompta";
        });

        Assert.Multiple(
            () => Assert.Same(header, registered.Options.PageHeader),
            () => Assert.Same(registered.Options.ViewModel, registered.ViewModel),
            () => Assert.Equal("LocalCompta", registered.ViewModel.LocalProviderId));
    }

    [Fact]
    public void AddAiHarnessWeb_WhenNoConfiguration_ShouldRegisterNoTemplateAndNoLocalProvider()
    {
        var registered = _registration.Register(configure: null);

        Assert.Multiple(
            () => Assert.Null(registered.Options.PageHeader),
            () => Assert.Null(registered.Options.Card),
            () => Assert.Null(registered.ViewModel.LocalProviderId));
    }
}
