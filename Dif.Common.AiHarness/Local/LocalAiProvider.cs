using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Providers;

namespace Dif.Common.AiHarness.Local;

/// <summary>The provider identifier the host chose for the local assistant (<c>AddLocal("LocalAssistant")</c>).</summary>
public sealed record LocalAiProvider(AiProviderId Id);

/// <summary>
/// The local engine's chat-completions adapter (OpenAI wire: <c>POST v1/chat/completions</c> and <c>GET v1/models</c>). The model sent is the engine
/// alias of the pinned settings, so a request can only reach the model whose hash was verified. A user key is refused: the platform credential is set
/// on the typed client, never passed through the port. The adapter never retries a turn.
/// </summary>
public sealed partial class LocalAiProviderAdapter(HttpClient http, LocalAiModelOptions options, LocalAiProvider provider) : IAiProviderAdapter
{
    public AiProviderId Provider => provider.Id;

    /// <summary>The engine alias the service exposes for the pinned model: <c>&lt;id&gt;@sha256:&lt;sha&gt;</c>.</summary>
    public static string EngineAlias(LocalAiModelOptions options) => $"{options.Model.Id}@sha256:{options.Model.Sha256}";

    public async Task<IReadOnlyList<string>> ListModelIdsAsync(string? apiKey, CancellationToken cancellationToken)
    {
        RefuseUserKey(apiKey);
        using var request = new HttpRequestMessage(HttpMethod.Get, "v1/models");
        using var document = await SendAsync(request, cancellationToken);
        return AiProviderHttp.Items(document.RootElement, "data")
            .Select(model => AiProviderHttp.ReadString(model, "id"))
            .Where(id => id.Length > 0)
            .ToList();
    }

    public async Task<AiChatResponse> CompleteAsync(string? apiKey, AiChatRequest request, CancellationToken cancellationToken)
    {
        RefuseUserKey(apiKey);
        ArgumentNullException.ThrowIfNull(request);
        var body = new JsonObject
        {
            ["model"] = EngineAlias(options),
            ["messages"] = new JsonArray(Messages(request).ToArray()),
            ["stream"] = false,
            ["temperature"] = options.Inference.Temperature,
            ["seed"] = options.Inference.Seed,
            ["max_tokens"] = Math.Min(request.MaxOutputTokens, options.Inference.MaxOutputTokens),
        };
        if (request.Tools.Count > 0)
        {
            body["tools"] = new JsonArray(request.Tools.Select(ToTool).ToArray());
            body["tool_choice"] = "auto";
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "v1/chat/completions") { Content = AiProviderHttp.JsonContent(body) };
        using var document = await SendAsync(httpRequest, cancellationToken);
        return ParseResponse(document.RootElement);
    }

    [GeneratedRegex("<think>.*?</think>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex ClosedThinkBlock();

    [GeneratedRegex("<think>.*$", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex OpenThinkBlock();

    private static void RefuseUserKey(string? apiKey)
    {
        if (apiKey is not null)
        {
            throw new ArgumentException("The local provider uses no user key.", nameof(apiKey));
        }
    }

    private static JsonObject ToTool(AiToolDeclaration tool) => new()
    {
        ["type"] = "function",
        ["function"] = new JsonObject
        {
            ["name"] = tool.Name,
            ["description"] = tool.Description,
            ["parameters"] = JsonNode.Parse(tool.InputSchema.ToJsonString()),
        },
    };

    /// <summary>
    /// The neutral messages in the chat-completions shape: the system prompt, the assistant text with its <c>tool_calls</c>, and each tool result as a
    /// <c>tool</c> message carrying the call id. Tool results are emitted before the user text of the same message.
    /// </summary>
    private static IEnumerable<JsonNode> Messages(AiChatRequest request)
    {
        if (request.SystemPrompt.Length > 0)
        {
            yield return new JsonObject { ["role"] = "system", ["content"] = request.SystemPrompt };
        }

        foreach (var message in request.Messages)
        {
            if (message.Role == AiChatRole.Assistant)
            {
                var text = string.Concat(message.Parts.OfType<AiTextPart>().Select(part => part.Text));
                var calls = message.Parts.OfType<AiToolCallPart>().ToList();
                if (text.Length == 0 && calls.Count == 0)
                {
                    continue;
                }

                var assistant = new JsonObject { ["role"] = "assistant", ["content"] = text.Length > 0 ? text : null };
                if (calls.Count > 0)
                {
                    assistant["tool_calls"] = new JsonArray(calls.Select(ToToolCall).ToArray());
                }

                yield return assistant;
                continue;
            }

            foreach (var result in message.Parts.OfType<AiToolResultPart>())
            {
                yield return new JsonObject { ["role"] = "tool", ["tool_call_id"] = result.ToolCallId, ["content"] = result.ResultJson };
            }

            var userText = string.Concat(message.Parts.OfType<AiTextPart>().Select(part => part.Text));
            if (userText.Length > 0)
            {
                yield return new JsonObject { ["role"] = "user", ["content"] = userText };
            }
        }
    }

    private static JsonObject ToToolCall(AiToolCallPart call) => new()
    {
        ["id"] = call.Id,
        ["type"] = "function",
        ["function"] = new JsonObject { ["name"] = call.Name, ["arguments"] = call.ArgumentsJson },
    };

    private static AiChatResponse ParseResponse(JsonElement root)
    {
        var choice = AiProviderHttp.Items(root, "choices").FirstOrDefault();
        var message = choice.ValueKind == JsonValueKind.Object && choice.TryGetProperty("message", out var messageElement) ? messageElement : default;
        var parts = new List<AiPart>();
        var text = StripThinking(AiProviderHttp.ReadString(message, "content"));
        if (text.Length > 0)
        {
            parts.Add(new AiTextPart(text));
        }

        var index = 0;
        foreach (var call in AiProviderHttp.Items(message, "tool_calls"))
        {
            var id = AiProviderHttp.ReadString(call, "id");
            parts.Add(new AiToolCallPart(
                id.Length > 0 ? id : $"call_{index}",
                AiProviderHttp.ReadString(FunctionOf(call), "name"),
                ArgumentsOf(FunctionOf(call))));
            index++;
        }

        var usage = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("usage", out var usageElement) ? usageElement : default;
        return new AiChatResponse(
            parts,
            new AiUsage(AiProviderHttp.ReadLong(usage, "prompt_tokens"), AiProviderHttp.ReadLong(usage, "completion_tokens")),
            AiProviderHttp.ReadString(choice, "finish_reason") == "length");
    }

    private static JsonElement FunctionOf(JsonElement call) =>
        call.ValueKind == JsonValueKind.Object && call.TryGetProperty("function", out var function) ? function : default;

    /// <summary>Arguments are a JSON string in the wire; an engine that sends an object is read as its raw text.</summary>
    private static string ArgumentsOf(JsonElement function)
    {
        if (function.ValueKind != JsonValueKind.Object || !function.TryGetProperty("arguments", out var arguments))
        {
            return "{}";
        }

        var text = arguments.ValueKind == JsonValueKind.String ? arguments.GetString() : arguments.GetRawText();
        return string.IsNullOrWhiteSpace(text) ? "{}" : text;
    }

    /// <summary>Removes the reasoning block of a thinking model; it is neither shown nor stored.</summary>
    private static string StripThinking(string text) =>
        OpenThinkBlock().Replace(ClosedThinkBlock().Replace(text, string.Empty), string.Empty).Trim();

    private async Task<JsonDocument> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            throw new AiProviderException(AiProviderErrorKind.Timeout);
        }
        catch (HttpRequestException)
        {
            throw new AiProviderException(AiProviderErrorKind.Other);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var diagnostic = await AiProviderHttp.DiagnosticOfAsync(request, response, cancellationToken);
                throw FromStatus((int)response.StatusCode, diagnostic);
            }

            var body = await AiProviderHttp.ReadCappedAsync(response, cancellationToken);
            try
            {
                return JsonDocument.Parse(body);
            }
            catch (JsonException)
            {
                throw new AiProviderException(AiProviderErrorKind.Other);
            }
        }
    }

    /// <summary>
    /// The engine's failures in the local vocabulary: a full context is a limit, a refused credential is a platform configuration fault (never "your
    /// key"), no free slot is busy, and anything else is an inference error.
    /// </summary>
    private static AiProviderException FromStatus(int statusCode, string diagnostic) => statusCode switch
    {
        400 when diagnostic.Contains("context", StringComparison.OrdinalIgnoreCase) => new AiProviderException(AiProviderErrorKind.ContextExceeded, null, diagnostic),
        401 or 403 => new AiProviderException(AiProviderErrorKind.Other, null, diagnostic),
        404 => new AiProviderException(AiProviderErrorKind.ModelNotFound, null, diagnostic),
        429 or 503 => new AiProviderException(AiProviderErrorKind.Overloaded, null, diagnostic),
        _ => new AiProviderException(AiProviderErrorKind.Other, null, diagnostic),
    };
}
