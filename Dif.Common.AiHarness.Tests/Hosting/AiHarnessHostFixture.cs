using Dif.Common.AiHarness.Application.Options;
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
    private readonly List<Action<IServiceCollection>> _beforeHarness = [];
    private readonly List<Action<IServiceCollection>> _afterHarness = [];
    private Action<AiHarnessOptions> _configure = _ => { };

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

    /// <summary>The code options of <c>AddAiHarness</c> (the configure delegate). Default: nothing.</summary>
    public AiHarnessHostFixture WithOptions(Action<AiHarnessOptions> configure)
    {
        _configure = configure;
        return this;
    }

    /// <summary>A host registration made before <c>AddAiHarness</c>.</summary>
    public AiHarnessHostFixture WithServiceBefore(Action<IServiceCollection> register)
    {
        _beforeHarness.Add(register);
        return this;
    }

    /// <summary>A host registration made after <c>AddAiHarness</c>.</summary>
    public AiHarnessHostFixture WithServiceAfter(Action<IServiceCollection> register)
    {
        _afterHarness.Add(register);
        return this;
    }

    public AiHarnessHostFixture Register()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(_settings).Build();
        foreach (var register in _beforeHarness)
        {
            register(_services);
        }

        _services.AddAiHarness(configuration, _configure);
        foreach (var register in _afterHarness)
        {
            register(_services);
        }

        return this;
    }

    /// <summary>Resolves a registered service from a new scope, the way a request does.</summary>
    public T Resolve<T>() where T : notnull
    {
        using var provider = _services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<T>();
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
