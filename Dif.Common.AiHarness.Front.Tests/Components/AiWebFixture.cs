using Bunit;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.Session;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web;
using Dif.Common.AiHarness.Web.Components.Shared.Connections;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>
/// Owns the rendering set-up of the screen tests: the DI of a host (the scripted API client, the texts, the host tenant, the screen options) and the
/// JavaScript modules of the package (loose: the calls are accepted, the focus and the clipboard are not run). The texts answer the keys by
/// default, so an assertion reads the key the component chose; <c>frenchTexts</c> uses the package resources instead.
/// </summary>
public sealed class AiWebFixture : TestContext
{
    public const string LocalProvider = "LocalCompta";

    private readonly AiHarnessWebOptions _options = new();
    private readonly FakeAiWebHost _host = new();
    private readonly AiScriptedHttp _http = new();
    private readonly AiKeyTexts _keyTexts = new();

    public AiWebFixture(bool frenchTexts = false)
    {
        _options.ViewModel.LocalProviderId = LocalProvider;

        // The poll of a running turn waits until it is cancelled, so no test spins on it.
        _options.ViewModel.Delay = (_, ct) => Task.Delay(Timeout.Infinite, ct);

        IAiTexts texts = frenchTexts ? new AiTexts(new AiClientTextOptions()) : _keyTexts;
        Services.AddSingleton(_options);
        Services.AddSingleton(_options.ViewModel);
        Services.AddSingleton(texts);
        Services.AddSingleton<IAiWebHost>(_host);
        Services.AddScoped<IAiHarnessClient>(_ => new AiHarnessClient(_http.Http, new AiHarnessClientOptions()));
        Services.AddScoped<AiChatSession>();

        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule("./_content/Dif.Common.AiHarness.Web/js/aih-focus.js");
        JSInterop.SetupModule("./_content/Dif.Common.AiHarness.Web/js/aih-chat.js");
        JSInterop.SetupModule("./_content/Dif.Common.AiHarness.Web/js/aih-clipboard.js");
    }

    /// <summary>The scripted API answers of the client.</summary>
    public AiScriptedHttp Http => _http;

    /// <summary>The chat session shared by the header and the panel.</summary>
    public AiChatSession Session => Services.GetRequiredService<AiChatSession>();

    /// <summary>The host tenant the screens read.</summary>
    public FakeAiWebHost Host => _host;

    /// <summary>The screen options (templates, ViewModel settings).</summary>
    public AiHarnessWebOptions Options => _options;

    /// <summary>Selects the host tenant; <paramref name="canAdminister"/> shows the policy links.</summary>
    public AiWebFixture WithTenant(Guid? tenant, bool canAdminister = false)
    {
        _host.CurrentTenant = tenant is null ? null : new AiWebTenant(tenant.Value, "Organisation test", canAdminister);
        return this;
    }

    /// <summary>A host text replaces a package text (the key chain of the texts).</summary>
    public AiWebFixture WithText(string key, string text)
    {
        _keyTexts.WithText(key, text);
        return this;
    }

    /// <summary>The page header of the host replaces the package header.</summary>
    public AiWebFixture WithPageHeaderTemplate(RenderFragment<AiPageHeaderModel> template)
    {
        _options.PageHeader = template;
        return this;
    }

    /// <summary>The card of the host replaces the package card.</summary>
    public AiWebFixture WithCardTemplate(RenderFragment<AiCardModel> template)
    {
        _options.Card = template;
        return this;
    }

    /// <summary>The number of confirmations the shared session reports (the header shows it).</summary>
    public AiWebFixture WithPendingCount(int count)
    {
        Session.SetPendingCount(count);
        return this;
    }

    /// <summary>Renders one provider card of the account page, built from the scripted client and the texts.</summary>
    public IRenderedComponent<AiProviderCard> RenderProviderCard(AiProviderOnboardingResponse info, AiConnectionResponse? connection)
    {
        var client = Services.GetRequiredService<IAiHarnessClient>();
        var card = new AiProviderCardViewModel(client, Services.GetRequiredService<IAiTexts>(), info, connection);
        return RenderComponent<AiProviderCard>(parameters => parameters.Add(p => p.Card, card));
    }

    /// <summary>The product name the MCP steps and the consent texts name.</summary>
    public AiWebFixture WithProductName(string name)
    {
        _options.ProductName = name;
        return this;
    }

    /// <summary>Opens the chat session (the panel and the header follow it).</summary>
    public AiWebFixture OpenPanel()
    {
        Session.Open();
        return this;
    }
}

/// <summary>The host tenant of the tests: a value that the test changes and that can raise the change notification.</summary>
public sealed class FakeAiWebHost : IAiWebHost
{
    public AiWebTenant? CurrentTenant { get; set; }

    public event Action? TenantChanged;

    public string ConnectionsUrl => "/account/ai";

    public string PolicyUrl(Guid tenantId) => $"/companies/{tenantId:D}/ai-policy";

    public string ConfirmationUrl(Guid tenantId, Guid actionId) => $"/companies/{tenantId:D}/ai/actions/{actionId:D}/confirm";

    public void RaiseTenantChanged() => TenantChanged?.Invoke();
}

/// <summary>Builds the host registration of the screens (<c>AddAiHarnessWeb</c>) and resolves what it registered.</summary>
public sealed class AiWebRegistrationFixture
{
    /// <summary>What the registration resolves: the screen options and the ViewModel options they carry.</summary>
    public sealed record Registered(AiHarnessWebOptions Options, AiViewModelOptions ViewModel);

    public Registered Register(Action<AiHarnessWebOptions>? configure)
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddAiHarnessWeb(configure);
        var provider = services.BuildServiceProvider();
        return new Registered(provider.GetRequiredService<AiHarnessWebOptions>(), provider.GetRequiredService<AiViewModelOptions>());
    }
}
