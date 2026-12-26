namespace Dif.Common.AiHarness.Providers;

using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.ValueObjects;

/// <summary>
/// Anthropic Messages adapter: <c>POST v1/messages</c> and <c>GET v1/models</c>. The key travels in <c>x-api-key</c> on each call and is never
/// stored. Tools are declared with <c>input_schema</c>; calls come back as <c>tool_use</c> blocks, and results go back as <c>tool_result</c> blocks
/// in a user message.
/// </summary>
public sealed class AnthropicProviderAdapter(HttpClient http) : IAiProviderAdapter
{
    /// <summary>The API version header that pins the request and response shapes of this adapter.</summary>
    public const string ApiVersion = "2023-06-01";

    private const int _maxModelPages = 10;

    public AiProviderId Provider => AiProviderId.Anthropic;

    public bool SupportsToolImages => true;

    public async Task<IReadOnlyList<string>> ListModelIdsAsync(string? apiKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(apiKey);
        var ids = new List<string>();
        string? afterId = null;
        for (var page = 0; page < _maxModelPages; page++)
        {
            var url = afterId is null
                ? "v1/models?limit=1000"
                : $"v1/models?limit=1000&after_id={Uri.EscapeDataString(afterId)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            AddHeaders(request, apiKey);
            using var document = await AiProviderHttp.SendAsync(http, request, cancellationToken);
            var root = document.RootElement;
            foreach (var model in AiProviderHttp.Items(root, "data"))
            {
                var id = AiProviderHttp.ReadString(model, "id");
                if (id.Length > 0)
                {
                    ids.Add(id);
                }
            }

            var hasMore = root.TryGetProperty("has_more", out var more) && more.ValueKind == JsonValueKind.True;
            afterId = AiProviderHttp.ReadString(root, "last_id");
            if (!hasMore || afterId.Length == 0)
            {
                break;
            }
        }

        return ids;
    }

    public async Task<AiChatResponse> CompleteAsync(string? apiKey, AiChatRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(apiKey);
        var body = new JsonObject
        {
            ["model"] = request.ModelId,
            ["max_tokens"] = request.MaxOutputTokens,
            ["system"] = request.SystemPrompt,
            ["messages"] = new JsonArray(request.Messages.Select(ToMessage).OfType<JsonNode>().ToArray()),
        };
        if (request.Tools.Count > 0)
        {
            body["tools"] = new JsonArray(request.Tools.Select(ToTool).ToArray());
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "v1/messages") { Content = AiProviderHttp.JsonContent(body) };
        AddHeaders(httpRequest, apiKey);
        using var document = await AiProviderHttp.SendAsync(http, httpRequest, cancellationToken);
        return ParseResponse(document.RootElement);
    }

    private static void AddHeaders(HttpRequestMessage request, string apiKey)
    {
        request.Headers.Add("x-api-key", apiKey);
        request.Headers.Add("anthropic-version", ApiVersion);
    }

    private static JsonObject ToTool(AiToolDeclaration tool) => new()
    {
        ["name"] = tool.Name,
        ["description"] = tool.Description,
        ["input_schema"] = JsonNode.Parse(tool.InputSchema.ToJsonString()),
    };

    private static JsonObject? ToMessage(AiChatMessage message)
    {
        var content = new JsonArray();
        foreach (var part in message.Parts)
        {
            switch (part)
            {
                case AiTextPart text:
                    content.Add(new JsonObject { ["type"] = "text", ["text"] = text.Text });
                    break;
                case AiToolCallPart call:
                    content.Add(new JsonObject
                    {
                        ["type"] = "tool_use",
                        ["id"] = call.Id,
                        ["name"] = call.Name,
                        ["input"] = AiProviderHttp.ParseObject(call.ArgumentsJson),
                    });
                    break;
                case AiToolResultPart result:
                    var block = new JsonObject
                    {
                        ["type"] = "tool_result",
                        ["tool_use_id"] = result.ToolCallId,
                        ["content"] = ToResultContent(result),
                    };
                    if (result.IsError)
                    {
                        block["is_error"] = true;
                    }

                    content.Add(block);
                    break;
            }
        }

        if (content.Count == 0)
        {
            return null;
        }

        return new JsonObject
        {
            ["role"] = message.Role == AiChatRole.Assistant ? "assistant" : "user",
            ["content"] = content,
        };
    }

    /// <summary>The result text alone, or the text then its images as content blocks.</summary>
    private static JsonNode ToResultContent(AiToolResultPart result)
    {
        if (result.Images.Count == 0)
        {
            return JsonValue.Create(result.ResultJson);
        }

        var blocks = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = result.ResultJson });
        foreach (var image in result.Images)
        {
            blocks.Add(new JsonObject
            {
                ["type"] = "image",
                ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = image.MediaType, ["data"] = image.ToBase64() },
            });
        }

        return blocks;
    }

    private static AiChatResponse ParseResponse(JsonElement root)
    {
        var parts = new List<AiPart>();
        foreach (var block in AiProviderHttp.Items(root, "content"))
        {
            var kind = AiProviderHttp.ReadString(block, "type");
            if (kind == "text")
            {
                parts.Add(new AiTextPart(AiProviderHttp.ReadString(block, "text")));
            }
            else if (kind == "tool_use")
            {
                parts.Add(new AiToolCallPart(
                    AiProviderHttp.ReadString(block, "id"),
                    AiProviderHttp.ReadString(block, "name"),
                    AiProviderHttp.RawOrEmptyObject(block, "input")));
            }
        }

        var usage = root.TryGetProperty("usage", out var usageElement) ? usageElement : default;
        var tokens = new AiUsage(
            AiProviderHttp.ReadLong(usage, "input_tokens"),
            AiProviderHttp.ReadLong(usage, "output_tokens"));
        // On its output limit the model may stop in the middle of a tool call: that call is incomplete and must not run.
        var truncated = AiProviderHttp.ReadString(root, "stop_reason") == "max_tokens";
        return new AiChatResponse(parts, tokens, truncated);
    }
}
