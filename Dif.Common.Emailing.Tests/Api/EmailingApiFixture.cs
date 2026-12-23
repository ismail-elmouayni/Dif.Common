namespace Dif.Common.Emailing.Tests.Api;

using System.Collections.Concurrent;
using System.Globalization;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Tests.Infrastructure;
using FluentResults;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

/// <summary>
/// Runs <see cref="SampleHost"/> in memory with a private catalog and database, ephemeral keys, a capturing sender and a capturing logger.
/// </summary>
public abstract class EmailingApiFixture(bool testApiEnabled, int emailingPerMinute) : IAsyncLifetime
{
    private readonly EmailingTestDirectory _directory = new();
    private readonly string _database = $"emailing-{Guid.NewGuid():N}";
    private WebApplication? _app;

    public CapturingEmailSender Emails { get; } = new();

    public CapturingLoggerProvider Logs { get; } = new();

    public HttpClient CreateClient() => _app!.GetTestClient();

    public Task InitializeAsync()
    {
        _app = SampleHost.Build("Development", Settings(), builder =>
        {
            builder.WebHost.UseTestServer();
            builder.Logging.ClearProviders().SetMinimumLevel(LogLevel.Information).AddProvider(Logs);
            builder.Services.AddDbContext<SampleContext>(options => options.UseInMemoryDatabase(_database));
            builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
            builder.Services.RemoveAll<IEmailSender>();
            builder.Services.AddSingleton<IEmailSender>(Emails);
        });
        return _app.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _app!.DisposeAsync();
        _directory.Dispose();
    }

    private Dictionary<string, string?> Settings() => new()
    {
        ["Emailing:TestApi:Enabled"] = testApiEnabled ? "true" : "false",
        ["Emailing:TestApi:PermitsPerMinute"] = emailingPerMinute.ToString(CultureInfo.InvariantCulture),
        ["Emailing:TemplatesPath"] = _directory.File(),
        ["Email:Host"] = "localhost",
        ["Email:Port"] = "2525",
        ["Email:SecureSocket"] = "None",
        ["Email:FromAddress"] = "no-reply@example.test",
        ["Email:PublicBaseUrl"] = "https://localhost:5103",
    };
}

/// <summary>The emailing budget is raised so that one class does not exhaust it.</summary>
public sealed class EmailingApiEnabledFixture() : EmailingApiFixture(testApiEnabled: true, emailingPerMinute: 100000);

/// <summary>The default budget of 10 calls per minute.</summary>
public sealed class EmailingRateLimitFixture() : EmailingApiFixture(testApiEnabled: true, emailingPerMinute: 10);

/// <summary>The operator API flag is off: its routes must not exist.</summary>
public sealed class EmailingApiDisabledFixture() : EmailingApiFixture(testApiEnabled: false, emailingPerMinute: 10);

/// <summary>Keeps the templated messages instead of sending them.</summary>
public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<TemplatedEmail> _sent = new();

    public IReadOnlyList<TemplatedEmail> Sent => [.. _sent];

    public Task<Result> SendAsync(TemplatedEmail message, CancellationToken cancellationToken)
    {
        _sent.Enqueue(message);
        return Task.FromResult(Result.Ok());
    }

    public Task<Result> SendAsync(ComposedEmail message, CancellationToken cancellationToken) => Task.FromResult(Result.Ok());
}

/// <summary>Keeps every log line as "category: message exception".</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _lines = new();

    public IReadOnlyList<string> Lines => [.. _lines];

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _lines);

    public void Dispose()
    {
    }

    private sealed class Logger(string category, ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            lines.Enqueue($"{category}: {formatter(state, exception)} {exception}");
    }
}
