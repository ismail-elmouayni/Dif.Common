using Dif.Common.AiHarness.Api;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Hosting;
using Dif.Common.AiHarness.Mcp;
using Dif.Common.AiHarness.Providers;
using Dif.Common.AiHarness.TestHost;
using Dif.Common.AiHarness.TestHost.Screens;
using Dif.Common.AiHarness.Web;
using Dif.Common.UseCaseHandling.Extensions;
using Microsoft.AspNetCore.Authentication;

var builder = WebApplication.CreateBuilder(args);

#region snippet-configuration
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Ai:Mcp:Enabled"] = "true",
    ["Ai:Mcp:PublicBaseUrl"] = "http://localhost",
    ["Ai:Mcp:WebBaseUrl"] = "http://localhost",
    ["Ai:Mcp:RequireHttps"] = "false",
});
#endregion

#region snippet-registration
builder.Services.AddMediatorPipeline(typeof(Program).Assembly);
builder.Services.AddAiHarness(builder.Configuration, options =>
{
    options.UseSimulatedProviders = true;
    options.Providers.AddAnthropic().AddOpenAi().AddGemini();
    options.Capabilities.Add(DummyCapabilities.ListItems);
    options.Capabilities.Add(DummyCapabilities.RenameItem);
    options.Capabilities.Add(DummyCapabilities.ExportItems);
    options.Capabilities.Add(DummyCapabilities.ListUnavailable);
    options.Routes.ConfigureTenantEndpoints = group => group.AddEndpointFilter<TenantRouteFilter>();
});
#endregion

#region snippet-host-ports
builder.Services.AddTestHostPorts();
#endregion

#region snippet-identity
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, TestBearerHandler>(TestBearer.Scheme, _ => { });
builder.Services.AddAiMcpAuth(builder.Configuration, auth => auth.TokenValidationScheme = TestBearer.Scheme);
#endregion

#region snippet-screens
builder.Services.AddAiHarnessWeb();
builder.Services.AddHttpClient("aih-self", client => client.BaseAddress = new Uri("http://localhost/"));
builder.Services.AddAiHarnessClient(services => services.GetRequiredService<IHttpClientFactory>().CreateClient("aih-self"));
builder.Services.AddSingleton<IAiWebHost, TestAiWebHost>();
builder.Services.AddRazorComponents();
builder.Services.AddAntiforgery();
#endregion

var app = builder.Build();

#region snippet-map
app.UseAuthentication();
app.UseAiMcpSecurity(enabled: true);
app.UseAuthorization();
app.MapAiHarness();
app.UseAntiforgery();
app.MapRazorComponents<App>();
#endregion

app.Run();

public partial class Program;
