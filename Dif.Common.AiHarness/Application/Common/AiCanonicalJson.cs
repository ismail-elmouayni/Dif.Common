using System.Text.Json.Nodes;

namespace Dif.Common.AiHarness.Application.Common;

/// <summary>
/// Canonical JSON for hashing: object properties sorted by name at every level, no whitespace. The same content always gives the same text, so an
/// argument or state hash changes only when the content does.
/// </summary>
public static class AiCanonicalJson
{
    public static string Canonicalize(JsonNode? node) => Sort(node)?.ToJsonString() ?? "null";

    private static JsonNode? Sort(JsonNode? node) => node switch
    {
        JsonObject obj => new JsonObject(obj
            .OrderBy(property => property.Key, StringComparer.Ordinal)
            .Select(property => KeyValuePair.Create(property.Key, Sort(property.Value)))),
        JsonArray array => new JsonArray(array.Select(item => Sort(item)).ToArray()),
        null => null,
        _ => JsonNode.Parse(node.ToJsonString()),
    };
}
