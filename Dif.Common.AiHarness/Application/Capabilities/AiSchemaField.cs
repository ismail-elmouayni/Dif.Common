using System.Text.Json.Nodes;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>One declared argument of a capability. The factories produce the JSON Schema fragment of each supported type.</summary>
public sealed record AiSchemaField(string Name, JsonObject Definition, bool Required)
{
    public static AiSchemaField Uuid(string name, string description, bool required = false) =>
        new(name, Typed("string", description, ("format", "uuid")), required);

    public static AiSchemaField Text(string name, string description, bool required = false, int maxLength = 200) =>
        new(name, Typed("string", description, ("maxLength", maxLength)), required);

    public static AiSchemaField Date(string name, string description, bool required = false) =>
        new(name, Typed("string", description, ("format", "date")), required);

    public static AiSchemaField Whole(string name, string description, int minimum, int maximum, bool required = false) =>
        new(name, Typed("integer", description, ("minimum", minimum), ("maximum", maximum)), required);

    public static AiSchemaField Number(string name, string description, bool required = false) =>
        new(name, Typed("number", description, ("minimum", 0)), required);

    public static AiSchemaField Flag(string name, string description, bool required = false) =>
        new(name, Typed("boolean", description), required);

    public static AiSchemaField OneOf(string name, string description, IEnumerable<string> values, bool required = false)
    {
        var allowed = new JsonArray(values.Select(value => (JsonNode)JsonValue.Create(value)!).ToArray());
        return new(name, Typed("string", description, ("enum", allowed)), required);
    }

    public static AiSchemaField ArrayOf(string name, string description, JsonObject items, int maxItems, bool required = false) =>
        new(name, Typed("array", description, ("items", items), ("maxItems", maxItems)), required);

    private static JsonObject Typed(string type, string description, params (string Key, object? Value)[] extras)
    {
        var node = new JsonObject
        {
            ["type"] = type,
            ["description"] = description,
        };
        foreach (var (key, value) in extras)
        {
            node[key] = value switch
            {
                JsonNode json => json,
                null => null,
                _ => JsonValue.Create(value),
            };
        }

        return node;
    }
}
