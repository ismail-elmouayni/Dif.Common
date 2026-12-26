namespace Dif.Common.AiHarness.Providers;

using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.ValueObjects;

/// <summary>
/// Gemini adapter (AI Studio key): <c>POST v1beta/models/{model}:generateContent</c> with <c>functionDeclarations</c>, and the model list filtered
/// on <c>generateContent</c> and on <see cref="GeminiModelFilter"/>. The key travels in <c>x-goog-api-key</c>. Gemini sends no call id, so the adapter synthesizes one per call; results
/// are matched by name. Declared schemas are reduced to the subset the API accepts. Shapes are covered by fixtures and confirmed in the manual check.
/// </summary>
public sealed class GeminiProviderAdapter(HttpClient http) : IAiProviderAdapter
{
    private const int _maxModelPages = 10;

    private static readonly HashSet<string> _allowedSchemaKeys =
    [
        "type", "format", "description", "nullable", "enum", "properties", "required", "items", "minItems", "maxItems",
    ];

    public AiProviderId Provider => AiProviderId.Gemini;

    public bool SupportsToolImages => true;

    public async Task<IReadOnlyList<string>> ListModelIdsAsync(string? apiKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(apiKey);
        var ids = new List<string>();
        string? pageToken = null;
        for (var page = 0; page < _maxModelPages; page++)
        {
            var url = pageToken is null
                ? "v1beta/models?pageSize=1000"
                : $"v1beta/models?pageSize=1000&pageToken={Uri.EscapeDataString(pageToken)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("x-goog-api-key", apiKey);
            using var document = await AiProviderHttp.SendAsync(http, request, cancellationToken);
            var root = document.RootElement;
            foreach (var model in AiProviderHttp.Items(root, "models"))
            {
                if (!AiProviderHttp.Items(model, "supportedGenerationMethods").Any(method => method.GetString() == "generateContent"))
                {
                    continue;
                }

                var name = AiProviderHttp.ReadString(model, "name");
                if (name.StartsWith("models/", StringComparison.Ordinal) && GeminiModelFilter.IsChatCapable(name["models/".Length..]))
                {
                    ids.Add(name["models/".Length..]);
                }
            }

            pageToken = AiProviderHttp.ReadString(root, "nextPageToken");
            if (pageToken.Length == 0)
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
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = request.SystemPrompt }) },
            ["contents"] = new JsonArray(request.Messages.Select(ToContent).OfType<JsonNode>().ToArray()),
            ["generationConfig"] = new JsonObject { ["maxOutputTokens"] = request.MaxOutputTokens },
        };
        if (request.Tools.Count > 0)
        {
            body["tools"] = new JsonArray(new JsonObject
            {
                ["functionDeclarations"] = new JsonArray(request.Tools.Select(ToDeclaration).ToArray()),
            });
        }

        var url = $"v1beta/models/{Uri.EscapeDataString(request.ModelId)}:generateContent";
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url) { Content = AiProviderHttp.JsonContent(body) };
        httpRequest.Headers.Add("x-goog-api-key", apiKey);
        using var document = await AiProviderHttp.SendAsync(http, httpRequest, cancellationToken);
        return ParseResponse(document.RootElement);
    }

    private static JsonObject ToDeclaration(AiToolDeclaration tool) => new()
    {
        ["name"] = tool.Name,
        ["description"] = tool.Description,
        ["parameters"] = SanitizeObject(tool.InputSchema),
    };

    /// <summary>
    /// Keeps the schema keywords Gemini accepts, uppercases the type names, and drops the rest (for example <c>additionalProperties</c>). A
    /// <c>format</c> is kept only where Gemini allows it for the type; otherwise it is moved into the description, so the model still sees it.
    /// </summary>
    internal static JsonObject SanitizeObject(JsonObject schema)
    {
        var result = new JsonObject();
        foreach (var (key, value) in schema)
        {
            if (value is null || key == "format" || !_allowedSchemaKeys.Contains(key))
            {
                continue;
            }

            result[key] = key switch
            {
                "type" when value is JsonValue && value.GetValueKind() == JsonValueKind.String =>
                    JsonValue.Create(value.GetValue<string>().ToUpperInvariant()),
                "properties" when value is JsonObject properties => SanitizeProperties(properties),
                "items" when value is JsonObject items => SanitizeObject(items),
                _ => JsonNode.Parse(value.ToJsonString()),
            };
        }

        if (schema["format"] is JsonValue formatValue && formatValue.TryGetValue(out string? format) && format is { Length: > 0 })
        {
            var type = result["type"]?.GetValue<string>();
            if (FormatAccepted(type, format))
            {
                result["format"] = format;
            }
            else
            {
                var description = result["description"]?.GetValue<string>();
                result["description"] = $"{(string.IsNullOrEmpty(description) ? string.Empty : description + " ")}Format attendu : {format}.";
            }
        }

        return result;
    }

    /// <summary>Gemini accepts <c>enum</c> and <c>date-time</c> on strings, and the 32- and 64-bit integer or floating formats on numbers.</summary>
    private static bool FormatAccepted(string? type, string format) => type switch
    {
        "STRING" => format is "enum" or "date-time",
        "INTEGER" or "NUMBER" => format is "int32" or "int64" or "float" or "double",
        _ => false,
    };

    private static JsonObject SanitizeProperties(JsonObject properties)
    {
        var result = new JsonObject();
        foreach (var (name, schema) in properties)
        {
            if (schema is JsonObject child)
            {
                result[name] = SanitizeObject(child);
            }
        }

        return result;
    }

    private static JsonObject? ToContent(AiChatMessage message)
    {
        var parts = new JsonArray();
        foreach (var part in message.Parts)
        {
            switch (part)
            {
                case AiTextPart text:
                    parts.Add(new JsonObject { ["text"] = text.Text });
                    break;
                case AiToolCallPart call:
                    var functionPart = new JsonObject
                    {
                        ["functionCall"] = new JsonObject
                        {
                            ["name"] = call.Name,
                            ["args"] = AiProviderHttp.ParseObject(call.ArgumentsJson),
                        },
                    };
                    // Gemini 2.5 and later reject a replayed call without its signature.
                    if (call.ProviderMetadata is { Length: > 0 } signature)
                    {
                        functionPart["thoughtSignature"] = signature;
                    }

                    parts.Add(functionPart);
                    break;
                case AiToolResultPart result:
                    parts.Add(new JsonObject
                    {
                        ["functionResponse"] = new JsonObject
                        {
                            ["name"] = result.Name,
                            ["response"] = AiProviderHttp.ParseObject(result.ResultJson),
                        },
                    });
                    break;
            }
        }

        // Images inside a functionResponse are read by the newest models only: they follow every response of the message, as parts of their own.
        foreach (var result in message.Parts.OfType<AiToolResultPart>().Where(result => result.Images.Count > 0))
        {
            parts.Add(new JsonObject { ["text"] = $"Images returned by {result.Name}:" });
            foreach (var image in result.Images)
            {
                parts.Add(new JsonObject
                {
                    ["inlineData"] = new JsonObject { ["mimeType"] = image.MediaType, ["data"] = image.ToBase64() },
                });
            }
        }

        if (parts.Count == 0)
        {
            return null;
        }

        return new JsonObject
        {
            ["role"] = message.Role == AiChatRole.Assistant ? "model" : "user",
            ["parts"] = parts,
        };
    }

    private static AiChatResponse ParseResponse(JsonElement root)
    {
        var parts = new List<AiPart>();
        var candidate = AiProviderHttp.Items(root, "candidates").FirstOrDefault();
        var content = candidate.ValueKind == JsonValueKind.Object && candidate.TryGetProperty("content", out var contentElement)
            ? contentElement
            : default;
        foreach (var part in AiProviderHttp.Items(content, "parts"))
        {
            if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
            {
                parts.Add(new AiTextPart(text.GetString() ?? string.Empty));
            }
            else if (part.TryGetProperty("functionCall", out var call) && call.ValueKind == JsonValueKind.Object)
            {
                // Gemini sends no call id: a fresh one per call keeps the pairing unique across the turn and across responses.
                var signature = AiProviderHttp.ReadString(part, "thoughtSignature");
                parts.Add(new AiToolCallPart(
                    $"call_{Guid.NewGuid():N}",
                    AiProviderHttp.ReadString(call, "name"),
                    AiProviderHttp.RawOrEmptyObject(call, "args"),
                    signature.Length > 0 ? signature : null));
            }
        }

        var usage = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("usageMetadata", out var usageElement) ? usageElement : default;
        return new AiChatResponse(
            parts,
            new AiUsage(AiProviderHttp.ReadLong(usage, "promptTokenCount"), AiProviderHttp.ReadLong(usage, "candidatesTokenCount")));
    }
}
