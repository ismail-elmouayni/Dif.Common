using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Local;

namespace Dif.Common.AiHarness.Tests.Hosting;

/// <summary>
/// The simulated mode (<c>Ai:Provider:UseFake</c>) keeps the platform-managed provider: its scripted adapter is registered and its model stays in the
/// catalog, so the local model appears in the model list as it did before the move (AC-3.5).
/// </summary>
public sealed class SimulatedLocalCatalogTests
{
    private const string LocalProvider = "LocalCompta";

    private static AiProviderId LocalId => AiProviderId.TryParse(LocalProvider, out var id) ? id : throw new InvalidOperationException("Invalid provider id.");

    [Fact]
    public void Catalog_WhenSimulatedWithLocalProvider_ShouldListTheLocalModel_AC3_5()
    {
        var fixture = new AiHarnessHostFixture()
            .WithSetting("Ai:Provider:UseFake", "true")
            .WithOptions(options =>
            {
                options.Providers.AddLocal(LocalProvider);
                options.Local.Enabled = true;
                options.Local.Model.Id = "qwen3-4b-instruct";
            })
            .Register();

        var models = fixture.Resolve<AiModelCatalog>().List();

        Assert.Contains(models, model => model.Provider == LocalId && model.ModelId == "qwen3-4b-instruct");
    }

    [Fact]
    public void Adapters_WhenSimulatedWithLocalProvider_ShouldHaveAnAdapterForTheLocalProvider_AC3_5()
    {
        var fixture = new AiHarnessHostFixture()
            .WithSetting("Ai:Provider:UseFake", "true")
            .WithOptions(options => options.Providers.AddLocal(LocalProvider))
            .Register();

        var adapters = fixture.Resolve<IEnumerable<IAiProviderAdapter>>();

        Assert.NotNull(AiProviderAdapters.Find(adapters, LocalId));
    }
}
