using System.Text.Json.Nodes;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>Builds the JSON Schema object of a capability's arguments. The tenant is never a field: it comes from the execution context.</summary>
public static class AiSchema
{
    public static JsonObject ForObject(params AiSchemaField[] fields)
    {
        var properties = new JsonObject();
        foreach (var field in fields)
        {
            properties[field.Name] = field.Definition.DeepClone();
        }

        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
        };
        var required = fields.Where(field => field.Required).Select(field => field.Name).ToArray();
        if (required.Length > 0)
        {
            schema["required"] = new JsonArray(required.Select(name => (JsonNode)JsonValue.Create(name)!).ToArray());
        }

        return schema;
    }
}
