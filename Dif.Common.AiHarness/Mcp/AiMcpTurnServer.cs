using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>
/// The internal MCP server of one platform-managed turn. It lists the capabilities permitted to this turn and serves each call through the common
/// executor. The user, the tenant and the conversation come only from the turn context it closes over: nothing from the arguments or the protocol
/// metadata. A call after the turn's expiry, or to a name that was not listed, is refused with a structured result and audited. It has no HTTP route
/// and lives only as long as its session.
/// </summary>
internal sealed class AiMcpTurnServer(
    AiTurnContext turn,
    IReadOnlyList<AiCapability> permitted,
    AiToolExecutor executor,
    AiToolResultLedger ledger,
    TimeProvider clock)
{
    /// <summary>The name announced to the in-process client. It is never visible outside the turn.</summary>
    public const string ServerName = "ai-harness-turn";

    private readonly Dictionary<string, AiCapability> _listed = permitted.ToDictionary(capability => capability.Name, StringComparer.Ordinal);
    private volatile Task? _running;

    /// <summary>
    /// The last call the server executed (or refused), while it may still touch the turn's scoped state. Null before any call. The session reads it
    /// to know whether the server is idle once the turn is over.
    /// </summary>
    public Task? Running => _running;

    public McpServer Create(ITransport transport) => McpServer.Create(
        transport,
        new McpServerOptions
        {
            ServerInfo = new Implementation { Name = ServerName, Version = "1.0.0" },
            Handlers = new McpServerHandlers
            {
                ListToolsHandler = ListToolsAsync,
                CallToolHandler = CallToolAsync,
            },
        });

    private ValueTask<ListToolsResult> ListToolsAsync(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken)
    {
        // Without annotations: the internal turn server keeps its behaviour.
        var tools = _listed.Values
            .Select(capability => AiMcpToolMapping.ToTool(capability))
            .ToList();
        return ValueTask.FromResult(new ListToolsResult { Tools = tools });
    }

    private async ValueTask<CallToolResult> CallToolAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken)
    {
        var name = request.Params?.Name ?? string.Empty;
        var arguments = ArgumentsOf(request.Params);
        if (clock.GetUtcNow() >= turn.ExpiresAt)
        {
            return await RefuseAsync(name, arguments, "turn_expired", AiServerTexts.Get("Mcp.TurnExpired"), cancellationToken);
        }

        if (!_listed.ContainsKey(name))
        {
            return await RefuseAsync(name, arguments, "tool_not_listed", AiServerTexts.Get("Mcp.ToolNotListed"), cancellationToken);
        }

        var result = await Track(executor.ExecuteAsync(Invocation(name, arguments), cancellationToken));
        ledger.Add(result);
        return ToCallResult(result);
    }

    private async Task<CallToolResult> RefuseAsync(string name, string arguments, string reason, string message, CancellationToken cancellationToken)
    {
        var result = await Track(executor.RefuseAsync(Invocation(name, arguments), reason, message));
        ledger.Add(result);
        return ToCallResult(result);
    }

    private Task<AiToolResult> Track(Task<AiToolResult> execution)
    {
        _running = execution;
        return execution;
    }

    private AiToolInvocation Invocation(string name, string arguments) => new(
        turn.UserId,
        turn.ConversationId,
        turn.Provider,
        turn.ModelId,
        Guid.NewGuid().ToString("N"),
        name,
        arguments,
        ledger.Count);

    /// <summary>A refusal or a failure is flagged as an error result, so the model reads it as a structured refusal and not as a success.</summary>
    private static CallToolResult ToCallResult(AiToolResult result) => new()
    {
        Content = [new TextContentBlock { Text = result.ResultJson }],
        IsError = result.Status is AiNames.ToolStatuses.Refused or AiNames.ToolStatuses.Failed,
    };

    private static string ArgumentsOf(CallToolRequestParams? parameters)
    {
        var arguments = new JsonObject();
        if (parameters?.Arguments is not null)
        {
            foreach (var (key, value) in parameters.Arguments)
            {
                arguments[key] = JsonNode.Parse(value.GetRawText());
            }
        }

        return arguments.ToJsonString();
    }
}
