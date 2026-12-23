using System.Net;
using Bunit;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.Session;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web;
using Dif.Common.AiHarness.Web.Components.Shared.Policy;
using Dif.Common.AiHarness.Web.Components.Views;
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

    private const string _clipboardModule = "./_content/Dif.Common.AiHarness.Web/js/aih-clipboard.js";

    private readonly AiHarnessWebOptions _options = new();
    private readonly FakeAiWebHost _host = new();
    private readonly AiScriptedHttp _http = new();
    private readonly AiKeyTexts _keyTexts = new();
    private readonly BunitJSModuleInterop _clipboard;
    private readonly BunitJSModuleInterop _focus;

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
        _focus = JSInterop.SetupModule("./_content/Dif.Common.AiHarness.Web/js/aih-focus.js");
        _focus.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule("./_content/Dif.Common.AiHarness.Web/js/aih-chat.js");
        _clipboard = JSInterop.SetupModule(_clipboardModule);
        _clipboard.Mode = JSRuntimeMode.Loose;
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

    public AiWebFixture WithAssistantHeader(bool enabled = true, bool suspended = false, string status = "Connected", int pendingCount = 0)
    {
        _options.ViewModel.LocalProviderId = null;
        WithTenant(AiTestData.Tenant);
        _http.Answer("GET", "/ai/connections", HttpStatusCode.OK, new[] { AiTestData.Connection(active: true, status: status) });
        _http.Answer("GET", AiTestData.TenantPath("/status"), HttpStatusCode.OK, AiTestData.TenantStatus(enabled, suspended, "Anthropic"));
        _http.Answer("GET", AiTestData.TenantPath("/actions/pending"), HttpStatusCode.OK, new PendingAiActionsResponse(pendingCount, []));
        return this;
    }

    /// <summary>
    /// Scripts the account page: Claude and OpenAI are offered, <paramref name="connections"/> are saved, one Claude model of each verdict is
    /// listed, and external MCP access is open with two connections on 45.
    /// </summary>
    public AiWebFixture WithAccountPage(params AiConnectionResponse[] connections)
    {
        _http.Answer("GET", "/ai/providers", HttpStatusCode.OK, new[] { AiTestData.AnthropicInfo(), AiTestData.OpenAiInfo() });
        _http.Answer("GET", "/ai/connections", HttpStatusCode.OK, connections);
        _http.Answer("GET", "/ai/connections/Anthropic/models", HttpStatusCode.OK, AiTestData.Models(
            "Anthropic",
            "claude-small",
            AiTestData.Model("claude-old", "Incompatible"),
            AiTestData.Model("claude-new", "NotTested"),
            AiTestData.Model("claude-small", "Compatible", "Claude petit")));
        _http.Answer("GET", "/ai/mcp/info", HttpStatusCode.OK, new McpServerInfoResponse("https://mcp.test/", true));
        _http.Answer("GET", "/ai/mcp/connections", HttpStatusCode.OK, AiTestData.Paged<McpConnectionResponse>(0));
        return this;
    }

    /// <summary>The local assistant of the current tenant, in one state.</summary>
    public AiWebFixture WithLocalStatus(LocalAiStatusResponse status)
    {
        _http.Answer("GET", AiTestData.TenantPath("/local/status"), HttpStatusCode.OK, status);
        return this;
    }

    /// <summary>Renders the account page and waits until it is loaded.</summary>
    public IRenderedComponent<AiConnectionsView> RenderAccountPage(string fragment = "")
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"/account/ai{fragment}");
        var view = RenderComponent<AiConnectionsView>();
        view.WaitForState(() => view.FindAll("#aih-account-panel-api [aria-busy='true']").Count == 0);
        return view;
    }

    /// <summary>
    /// Scripts the administration page: the policy, Claude and OpenAI offered, the connections of the tenant and its action log. The clock stands at
    /// <see cref="AiTestData.Now"/>.
    /// </summary>
    public AiWebFixture WithPolicyPage(
        AiPolicyResponse policy,
        IReadOnlyList<McpConnectionResponse>? connections = null,
        IReadOnlyList<AiActionAuditResponse>? actions = null)
    {
        _options.ViewModel.Clock = new FixedClock(AiTestData.Now);
        _http.Answer("GET", AiTestData.TenantPath("/policy"), HttpStatusCode.OK, policy);
        _http.Answer("GET", "/ai/providers", HttpStatusCode.OK, new[] { AiTestData.AnthropicInfo(), AiTestData.OpenAiInfo() });
        _http.Answer("GET", AiTestData.TenantPath("/mcp/connections"), HttpStatusCode.OK, AiTestData.Paged(connections?.Count ?? 0, [.. connections ?? []]));
        if (actions is not null)
        {
            _http.Answer("GET", AiTestData.TenantPath("/actions"), HttpStatusCode.OK, AiTestData.Paged(actions.Count, [.. actions]));
        }

        return this;
    }

    /// <summary>Renders the administration page and waits until it is loaded.</summary>
    public IRenderedComponent<AiPolicyView> RenderPolicyPage(string fragment = "")
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"/screens/policy{fragment}");
        var view = RenderComponent<AiPolicyView>(parameters => parameters.Add(p => p.TenantId, AiTestData.Tenant));
        view.WaitForState(() => view.FindAll("[aria-busy='true']").Count == 0);
        return view;
    }

    /// <summary>The clipboard of the browser refuses the copy.</summary>
    public AiWebFixture WithClipboardRefused()
    {
        _clipboard.SetupVoid("writeText", _ => true).SetException(new JSException("denied"));
        return this;
    }

    /// <summary>The clipboard module cannot be loaded.</summary>
    public AiWebFixture WithClipboardModuleMissing()
    {
        JSInterop.AddInvocationHandler(new MissingModule(_clipboardModule));
        return this;
    }

    /// <summary>The elements a screen gave the focus to, in order.</summary>
    public IReadOnlyList<string?> FocusedIds => _focus.Invocations["focusId"].Select(call => call.Arguments[0]?.ToString()).ToList();

    /// <summary>The calls made to the clipboard module.</summary>
    public IReadOnlyList<string> ClipboardCalls => _clipboard.Invocations.Select(call => $"{call.Identifier} {call.Arguments[0]}").ToList();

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

/// <summary>A JavaScript module whose import fails.</summary>
public sealed class MissingModule : JSRuntimeInvocationHandlerBase<IJSObjectReference>
{
    public MissingModule(string path)
        : base(call => call.Identifier == "import" && Equals(call.Arguments[0], path), isCatchAllHandler: false) =>
        SetExceptionBase(new JSException("not found"));
}

/// <summary>The host tenant of the tests: a value that the test changes and that can raise the change notification.</summary>
public sealed class FakeAiWebHost : IAiWebHost
{
    public AiWebTenant? CurrentTenant { get; set; }

    public event Action? TenantChanged;

    public string ConnectionsUrl => "/account/ai";

    public string PolicyUrl(Guid tenantId) => $"/companies/{tenantId:D}/ai-policy";

    public string ConfirmationUrl(Guid tenantId, Guid actionId) => $"/companies/{tenantId:D}/ai/actions/{actionId:D}/confirm";

    /// <summary>The names the host knows in <see cref="AiTestData.Tenant"/>, by user identifier.</summary>
    public Dictionary<Guid, string> MemberNames { get; } = [];

    /// <summary>The names the host knows in the other tenants.</summary>
    public Dictionary<Guid, string> OtherMemberNames { get; } = [];

    public Task<IReadOnlyDictionary<Guid, string>> ListMemberNamesAsync(Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(tenantId == AiTestData.Tenant ? MemberNames : OtherMemberNames);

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
