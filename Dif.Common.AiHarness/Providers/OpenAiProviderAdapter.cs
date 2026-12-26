namespace Dif.Common.AiHarness.Providers;

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.ValueObjects;

/// <summary>
/// OpenAI Responses adapter: <c>POST v1/responses</c> with function tools, and <c>GET v1/models</c>. The key travels in
/// <c>Authorization: Bearer</c> on each call. A call comes back as a <c>function_call</c> item; its result goes back as a
/// <c>function_call_output</c> item with the same <c>call_id</c>. The request shape is covered by fixtures; it must be confirmed against the
/// current API documentation in the manual integration check (spec Q11, design section 8).
/// </summary>
public sealed class OpenAiProviderAdapter(HttpClient http) : IAiProviderAdapter
{
    public AiProviderId Provider => AiProviderId.OpenAI;

    public bool SupportsToolImages => true;

    public bool SupportsWebSearch => true;

    public async Task<IReadOnlyList<string>> ListModelIdsAsync(string? apiKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(apiKey);
        using var request = new HttpRequestMessage(HttpMethod.Get, "v1/models");
        request.Headers.Add("Authorization", $"Bearer {apiKey}");
        using var document = await AiProviderHttp.SendAsync(http, request, cancellationToken);
        // Embeddings, speech and image models are listed too; only the chat and generation ids are offered.
        return AiProviderHttp.Items(document.RootElement, "data")
            .Select(model => AiProviderHttp.ReadString(model, "id"))
            .Where(OpenAiModelFilter.IsChatCapable)
            .ToList();
    }

    public async Task<AiChatResponse> CompleteAsync(string? apiKey, AiChatRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(apiKey);
        var body = new JsonObject
        {
            ["model"] = request.ModelId,
            ["instructions"] = request.SystemPrompt,
            ["input"] = new JsonArray(ToInput(request.Messages).ToArray()),
            ["max_output_tokens"] = request.MaxOutputTokens,
            ["store"] = false,
            // Reasoning items come back encrypted, so the calls that follow them can be replayed with the reasoning they were made with.
            ["include"] = new JsonArray("reasoning.encrypted_content"),
        };
        if (request.Tools.Count > 0)
        {
            body["tools"] = new JsonArray(request.Tools.Select(ToTool).ToArray());
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "v1/responses") { Content = AiProviderHttp.JsonContent(body) };
        httpRequest.Headers.Add("Authorization", $"Bearer {apiKey}");
        using var document = await AiProviderHttp.SendAsync(http, httpRequest, cancellationToken);
        return ParseResponse(document.RootElement);
    }

    /// <summary>One call with the built-in <c>web_search</c> tool; <c>max_tool_calls</c> limits it to one use.</summary>
    public async Task<AiWebSearchAnswer> SearchWebAsync(string? apiKey, AiWebSearchRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(apiKey);
        ArgumentNullException.ThrowIfNull(request);
        var tool = new JsonObject { ["type"] = "web_search" };
        if (request.CountryCode is { } country)
        {
            tool["user_location"] = new JsonObject { ["type"] = "approximate", ["country"] = country };
        }

        var body = new JsonObject
        {
            ["model"] = request.ModelId,
            ["instructions"] = AiWebSearchRequest.Instructions,
            ["input"] = request.Question,
            ["max_output_tokens"] = request.MaxOutputTokens,
            ["max_tool_calls"] = 1,
            ["store"] = false,
            ["tools"] = new JsonArray(tool),
        };
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "v1/responses") { Content = AiProviderHttp.JsonContent(body) };
        httpRequest.Headers.Add("Authorization", $"Bearer {apiKey}");
        using var document = await AiProviderHttp.SendAsync(http, httpRequest, cancellationToken);
        return ParseSearch(document.RootElement);
    }

    private static AiWebSearchAnswer ParseSearch(JsonElement root)
    {
        var text = new StringBuilder();
        var sources = new List<AiWebSource>();
        var failed = false;
        foreach (var item in AiProviderHttp.Items(root, "output"))
        {
            var kind = AiProviderHttp.ReadString(item, "type");
            if (kind == "web_search_call")
            {
                text.Clear();
                failed = AiProviderHttp.ReadString(item, "status") == "failed";
            }
            else if (kind == "message")
            {
                foreach (var content in AiProviderHttp.Items(item, "content").Where(content => AiProviderHttp.ReadString(content, "type") == "output_text"))
                {
                    text.Append(AiProviderHttp.ReadString(content, "text"));
                    sources.AddRange(AiProviderHttp.Items(content, "annotations")
                        .Where(annotation => AiProviderHttp.ReadString(annotation, "type") == "url_citation")
                        .Select(annotation => new AiWebSource(AiProviderHttp.ReadString(annotation, "title"), AiProviderHttp.ReadString(annotation, "url"))));
                }
            }
        }

        return new AiWebSearchAnswer(text.ToString(), sources, UsageOf(root), failed);
    }

    private static AiUsage UsageOf(JsonElement root)
    {
        var usage = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("usage", out var element) ? element : default;
        return new AiUsage(AiProviderHttp.ReadLong(usage, "input_tokens"), AiProviderHttp.ReadLong(usage, "output_tokens"));
    }

    private static JsonObject ToTool(AiToolDeclaration tool) => new()
    {
        ["type"] = "function",
        ["name"] = tool.Name,
        ["description"] = tool.Description,
        ["parameters"] = JsonNode.Parse(tool.InputSchema.ToJsonString()),
    };

    private static IEnumerable<JsonNode> ToInput(IReadOnlyList<AiChatMessage> messages)
    {
        foreach (var message in messages)
        {
            var role = message.Role == AiChatRole.Assistant ? "assistant" : "user";
            foreach (var part in message.Parts)
            {
                switch (part)
                {
                    case AiTextPart text:
                        yield return new JsonObject { ["role"] = role, ["content"] = text.Text };
                        break;
                    case AiToolCallPart call:
                        foreach (var reasoning in ReasoningItems(call.ProviderMetadata))
                        {
                            yield return reasoning;
                        }

                        yield return new JsonObject
                        {
                            ["type"] = "function_call",
                            ["call_id"] = call.Id,
                            ["name"] = call.Name,
                            ["arguments"] = call.ArgumentsJson,
                        };
                        break;
                    case AiToolResultPart result:
                        yield return new JsonObject
                        {
                            ["type"] = "function_call_output",
                            ["call_id"] = result.ToolCallId,
                            ["output"] = ToOutput(result),
                        };
                        break;
                }
            }
        }
    }

    /// <summary>
    /// The reasoning items stored with a call, as a JSON array text. They are returned by the API in the same output, just before the call they belong to.
    /// </summary>
    private static IEnumerable<JsonNode> ReasoningItems(string? metadata)
    {
        if (metadata is null || JsonNode.Parse(metadata) is not JsonArray items)
        {
            yield break;
        }

        foreach (var item in items)
        {
            if (item is not null)
            {
                yield return JsonNode.Parse(item.ToJsonString())!;
            }
        }
    }

    /// <summary>The result text alone, or the text then its images as input items.</summary>
    private static JsonNode ToOutput(AiToolResultPart result)
    {
        if (result.Images.Count == 0)
        {
            return JsonValue.Create(result.ResultJson);
        }

        var items = new JsonArray(new JsonObject { ["type"] = "input_text", ["text"] = result.ResultJson });
        foreach (var image in result.Images)
        {
            items.Add(new JsonObject
            {
                ["type"] = "input_image",
                ["image_url"] = $"data:{image.MediaType};base64,{image.ToBase64()}",
            });
        }

        return items;
    }

    private static AiChatResponse ParseResponse(JsonElement root)
    {
        var parts = new List<AiPart>();
        var pendingReasoning = new JsonArray();
        foreach (var item in AiProviderHttp.Items(root, "output"))
        {
            var kind = AiProviderHttp.ReadString(item, "type");
            if (kind == "reasoning")
            {
                pendingReasoning.Add(JsonNode.Parse(item.GetRawText()));
            }
            else if (kind == "message")
            {
                foreach (var content in AiProviderHttp.Items(item, "content"))
                {
                    if (AiProviderHttp.ReadString(content, "type") == "output_text")
                    {
                        parts.Add(new AiTextPart(AiProviderHttp.ReadString(content, "text")));
                    }
                }
            }
            else if (kind == "function_call")
            {
                var metadata = pendingReasoning.Count > 0 ? pendingReasoning.ToJsonString() : null;
                pendingReasoning = new JsonArray();
                parts.Add(new AiToolCallPart(
                    AiProviderHttp.ReadString(item, "call_id"),
                    AiProviderHttp.ReadString(item, "name"),
                    AiProviderHttp.ReadString(item, "arguments") is { Length: > 0 } arguments ? arguments : "{}",
                    metadata));
            }
        }

        return new AiChatResponse(parts, UsageOf(root));
    }
}
