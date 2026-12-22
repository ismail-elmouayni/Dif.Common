using System.Text.Json;

namespace Dif.Common.AiHarness.Application.Common;

/// <summary>JSON options of the assistant's payloads (tool results, summaries). Web defaults: camelCase properties.</summary>
public static class AiJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
