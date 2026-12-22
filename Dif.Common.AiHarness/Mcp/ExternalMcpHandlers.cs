using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Mcp.CallMcpTool;
using Dif.Common.AiHarness.Application.Mcp.ListMcpTools;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.UseCaseHandling.Pipeline;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>
/// The handlers of the external MCP server. They hold no rule: they delegate to the application handlers through the mediator and map the outcome.
/// A failed use case becomes a structured error result, never a transport error.
/// </summary>
public static class ExternalMcpHandlers
{
    public static async ValueTask<ListToolsResult> ListToolsAsync(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken)
    {
        var mediator = request.Services!.GetRequiredService<IMediator>();
        var listed = await mediator.SendAsync<ListMcpToolsQuery, IReadOnlyList<McpToolDescriptor>>(new ListMcpToolsQuery(), cancellationToken);
        var tools = listed.IsFailed
            ? []
            : listed.Value.Select(descriptor => AiMcpToolMapping.ToTool(descriptor)).ToList();
        return new ListToolsResult { Tools = tools };
    }

    public static async ValueTask<CallToolResult> CallToolAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken)
    {
        var mediator = request.Services!.GetRequiredService<IMediator>();
        var name = request.Params?.Name ?? string.Empty;
        var result = await mediator.SendAsync<CallMcpToolCommand, McpToolOutcome>(
            new CallMcpToolCommand(name, ArgumentsJson(request.Params)),
            cancellationToken);
        return result.IsFailed
            ? AiMcpToolMapping.ToCallResult(McpToolOutcome.Failure(AiServerTexts.Get("Mcp.CallFailed")))
            : AiMcpToolMapping.ToCallResult(result.Value);
    }

    /// <summary>The arguments as the model sent them, as a JSON object text. Their content is never trusted: the application layer reads only the tool's own fields.</summary>
    private static string ArgumentsJson(CallToolRequestParams? parameters)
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
