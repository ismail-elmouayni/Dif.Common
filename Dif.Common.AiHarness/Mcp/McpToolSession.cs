using System.Diagnostics;
using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>
/// The MCP session of one turn: a real SDK client and server joined by two in-process pipes. Nothing is routed or listened on, and the pipes exist
/// only while the session is open. Disposing it stops the server and the client, so a later call fails. A transport failure during a call is an
/// interruption: it returns a structured failure to the model and never a success.
/// </summary>
internal sealed class McpToolSession : IAiToolSession
{
    /// <summary>How long a stopped turn waits for the server to answer a call it started.</summary>
    private static readonly TimeSpan _settleGrace = TimeSpan.FromSeconds(10);

    private readonly Pipe _clientToServer = new();
    private readonly Pipe _serverToClient = new();
    private readonly AiToolResultLedger _ledger;
    private readonly AiToolSessionTrace _trace = new();
    private readonly CancellationTokenSource _serverStop = new();
    private AiMcpTurnServer? _turnServer;
    private McpServer? _server;
    private McpClient? _client;
    private Task? _serverRun;
    private bool _disposed;

    private McpToolSession(AiToolResultLedger ledger)
    {
        _ledger = ledger;
    }

    public AiToolSessionTrace Trace => _trace;

    public static async Task<McpToolSession> OpenAsync(
        AiTurnContext turn,
        IReadOnlyList<AiCapability> permitted,
        AiToolExecutor executor,
        AiToolResultLedger ledger,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var session = new McpToolSession(ledger);
        try
        {
            var serverTransport = new StreamServerTransport(session._clientToServer.Reader.AsStream(), session._serverToClient.Writer.AsStream());
            session._turnServer = new AiMcpTurnServer(turn, permitted, executor, ledger, clock);
            session._server = session._turnServer.Create(serverTransport);
            session._serverRun = session._server.RunAsync(session._serverStop.Token);
            var clientTransport = new StreamClientTransport(session._clientToServer.Writer.AsStream(), session._serverToClient.Reader.AsStream());
            session._client = await McpClient.CreateAsync(clientTransport, cancellationToken: cancellationToken);
            session._trace.MarkInitialized();
            return session;
        }
        catch (Exception exception) when (exception is McpException or IOException or InvalidOperationException)
        {
            await session.DisposeAsync();
            throw new AiToolSessionException(AiServerTexts.Get("Session.InitFailed"), exception);
        }
        catch
        {
            await session.DisposeAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<AiToolDeclaration>> ListToolsAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        IList<McpClientTool> tools;
        try
        {
            tools = await Client.ListToolsAsync(cancellationToken: cancellationToken);
        }
        catch (Exception exception) when (exception is McpException or IOException or InvalidOperationException)
        {
            throw new AiToolSessionException(AiServerTexts.Get("Session.ListFailed"), exception);
        }

        _trace.MarkToolsListed(tools.Count);
        return tools
            .Select(tool => new AiToolDeclaration(tool.Name, tool.Description ?? string.Empty, SchemaOf(tool.ProtocolTool.InputSchema)))
            .ToList();
    }

    public async Task<AiToolResult> CallAsync(AiToolCallPart toolCall, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(toolCall);
        var before = _ledger.Count;
        var started = Stopwatch.GetTimestamp();
        AiToolResult result;
        try
        {
            // The call is not cancelled on the wire: the server finishes what it started, so an executed action is in the ledger before the turn saves.
            // A stop or the deadline stops the wait only after the settle grace (see SettleAsync).
            await SettleAsync(Client.CallToolAsync(toolCall.Name, ArgumentsOf(toolCall.ArgumentsJson), cancellationToken: CancellationToken.None).AsTask(), cancellationToken);
            result = _ledger.Count > before && _ledger.Last is { } stored ? stored : Interrupted();
        }
        catch (Exception exception) when (exception is McpException or IOException or InvalidOperationException)
        {
            result = Interrupted();
        }

        _trace.RecordCall(toolCall.Name, result.Status, Stopwatch.GetElapsedTime(started));
        return result;
    }

    /// <summary>False while the server still executes a call of this turn after the session ended. The turn must not persist through its scoped state then.</summary>
    public bool IsQuiescent => _turnServer?.Running is not { IsCompleted: false };

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_client is not null)
        {
            await _client.DisposeAsync();
        }

        _serverStop.Cancel();
        _clientToServer.Writer.Complete();
        _serverToClient.Writer.Complete();

        // The server's own shutdown waits for a call it still executes, and that call uses the turn's scoped state. The wait is bounded: past the
        // grace the server is left to finish on its own, the session stays not quiescent and nothing is disposed under the running call.
        if (!await SettleServerAsync())
        {
            return;
        }

        await ShutDownServerAsync();
        _serverStop.Dispose();
    }

    /// <summary>Stops the server and waits for its run loop. Called only when no call of the server is running.</summary>
    private async Task ShutDownServerAsync()
    {
        if (_serverRun is not null)
        {
            try
            {
                await _serverRun;
            }
            catch (OperationCanceledException)
            {
                // The server stopped on purpose: the turn is over.
            }
            catch (Exception exception) when (exception is McpException or IOException or InvalidOperationException)
            {
                // A server that failed while closing has nothing left to report to the finished turn.
            }
        }

        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
    }

    private McpClient Client => _client ?? throw new InvalidOperationException("The MCP session is not open.");

    /// <summary>
    /// Waits, for the settle grace only, for a call the server still executes. Returns false when the call outlives the grace.
    /// </summary>
    private async Task<bool> SettleServerAsync()
    {
        var running = _turnServer?.Running;
        if (running is null || running.IsCompleted)
        {
            return true;
        }

        try
        {
            await running.WaitAsync(_settleGrace, CancellationToken.None);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
        catch (Exception)
        {
            // The call failed by itself: the model was answered, or the turn is over.
            return true;
        }
    }

    /// <summary>
    /// Waits for the server's answer. When the turn is stopped or past its deadline, the answer is still awaited for the grace period, so a write the
    /// server executed is recorded before the turn saves. Otherwise the turn's cancellation is raised as-is.
    /// </summary>
    private static async Task<CallToolResult> SettleAsync(Task<CallToolResult> pending, CancellationToken cancellationToken)
    {
        try
        {
            return await pending.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            try
            {
                return await pending.WaitAsync(_settleGrace, CancellationToken.None);
            }
            catch (TimeoutException)
            {
                throw new OperationCanceledException(cancellationToken);
            }
        }
    }

    private static AiToolResult Interrupted() => new(
        AiNames.ToolStatuses.Failed,
        AiToolError.Interrupted(AiServerTexts.Get("Tool.Interrupted")).ToPayload("interrupted").ToJsonString(),
        null);

    private static JsonObject SchemaOf(JsonElement schema) =>
        JsonNode.Parse(schema.GetRawText()) as JsonObject ?? new JsonObject { ["type"] = "object" };

    /// <summary>The model's arguments as the protocol's dictionary. Malformed JSON becomes no arguments, which the executor refuses by its schema.</summary>
    private static Dictionary<string, object?> ArgumentsOf(string json)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            return parsed?.ToDictionary(pair => pair.Key, pair => (object?)pair.Value, StringComparer.Ordinal) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
