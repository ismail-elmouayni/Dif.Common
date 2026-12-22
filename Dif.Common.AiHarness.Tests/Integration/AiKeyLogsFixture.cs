using System.Collections;
using System.Collections.Concurrent;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Providers;
using Dif.Common.AiHarness.Tests.Providers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>
/// The TestHost with every log of the host captured (all levels, all categories), and with the real Anthropic adapter in place of the scripted one, so a
/// provider error body travels through the package's own diagnostic path. The provider answers come from <see cref="Replies"/>, in order.
/// </summary>
public sealed class AiKeyLogsFixture : AiTestHostFixture
{
    private readonly CapturedLogs _logs = new();

    public RecordingProviderHandler Replies { get; } = new();

    /// <summary>Every log entry written by the host since the fixture started.</summary>
    public IReadOnlyCollection<CapturedLog> Logs => _logs.Entries;

    /// <summary>The provider refuses the next call and echoes the key in its error body, as a misconfigured proxy may do.</summary>
    public AiKeyLogsFixture RefuseNextCallEchoingTheKey()
    {
        Replies.Reply(401, "{\"type\":\"error\",\"error\":{\"type\":\"authentication_error\",\"message\":\"invalid x-api-key: " + AiTestHostScenario.ApiKey + "\"}}");
        return this;
    }

    /// <summary>The provider lists one model for the next model listing (the key check of a save).</summary>
    public AiKeyLogsFixture AcceptModelListing()
    {
        Replies.Reply(200, "{\"data\":[{\"id\":\"claude-sonnet-5-5\"}],\"has_more\":false}");
        return this;
    }

    /// <summary>The provider accepts a connection test: the model listing that finds the model, then a completion that calls the probe tool.</summary>
    public AiKeyLogsFixture AcceptConnectionTest()
    {
        AcceptModelListing();
        Replies.Reply(200, "{\"content\":[{\"type\":\"tool_use\",\"id\":\"tu_1\",\"name\":\"ping\",\"input\":{}}],\"usage\":{\"input_tokens\":1,\"output_tokens\":1},\"stop_reason\":\"tool_use\"}");
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Trace);
            logging.AddProvider(_logs);
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAiProviderAdapter>();
            services.AddSingleton<IAiProviderAdapter>(new AnthropicProviderAdapter(new HttpClient(Replies) { BaseAddress = new Uri("https://api.anthropic.com/") }));
        });
    }
}

/// <summary>One captured log entry: the level, the category, the formatted message, the structured state as text, and the exception as text.</summary>
public sealed record CapturedLog(LogLevel Level, string Category, string Message, string State, string Exception)
{
    /// <summary>Every text the entry carries, joined: the message, the state values and the exception with its inner exceptions.</summary>
    public string AllText => string.Join('\n', Message, State, Exception);
}

/// <summary>Collects the log entries of the host in memory.</summary>
public sealed class CapturedLogs : ILoggerProvider
{
    public ConcurrentQueue<CapturedLog> Queue { get; } = new();

    public IReadOnlyCollection<CapturedLog> Entries => Queue.ToArray();

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class CapturingLogger(CapturedLogs owner, string category) : ILogger
    {
        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NoScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            owner.Queue.Enqueue(new CapturedLog(logLevel, category, formatter(state, exception), StateText(state), exception?.ToString() ?? string.Empty));

        private static string StateText<TState>(TState state) => state switch
        {
            null => string.Empty,
            IEnumerable<KeyValuePair<string, object?>> values => string.Join(" ", values.Select(pair => $"{pair.Key}={pair.Value}")),
            IEnumerable entries when state is not string => string.Join(" ", entries.Cast<object?>().Select(item => item?.ToString())),
            _ => state.ToString() ?? string.Empty,
        };

        private sealed class NoScope : IDisposable
        {
            public static readonly NoScope Instance = new();

            public void Dispose()
            {
            }
        }
    }
}
