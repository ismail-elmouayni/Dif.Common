using Dif.Common.AiHarness.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Dif.Common.AiHarness.Tests.Hosting;

/// <summary>Builds a host container with the harness registered and nothing else: the scenarios of the registration tests.</summary>
public sealed class AiHarnessHostFixture
{
    private readonly ServiceCollection _services = new();

    public AiHarnessHostFixture()
    {
        _services.AddLogging();
        _services.AddSingleton<IHostEnvironment>(new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = "Development" });
    }
    private readonly Dictionary<string, string?> _settings = new();

    public AiHarnessHostFixture WithSetting(string key, string? value)
    {
        _settings[key] = value;
        return this;
    }

    public AiHarnessHostFixture WithHostEnvironment(string environment)
    {
        _services.Replace(ServiceDescriptor.Singleton<IHostEnvironment>(new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = environment }));
        return this;
    }

    public AiHarnessHostFixture Register()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(_settings).Build();
        _services.AddAiHarness(configuration, _ => { });
        return this;
    }

    /// <summary>Runs the startup check the way the host does, and returns its failure message (empty when it passes).</summary>
    public async Task<string> RunStartupCheckAsync()
    {
        using var provider = _services.BuildServiceProvider();
        var check = provider.GetServices<IHostedService>().OfType<AiHarnessStartupCheck>().Single();
        try
        {
            await check.StartAsync(CancellationToken.None);
            return string.Empty;
        }
        catch (InvalidOperationException exception)
        {
            return exception.Message;
        }
    }

    public IServiceCollection Services => _services;
}
