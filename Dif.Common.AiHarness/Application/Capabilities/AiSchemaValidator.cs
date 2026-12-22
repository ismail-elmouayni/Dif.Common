using System.Globalization;
using System.Text.Json.Nodes;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// Validates model arguments against a capability schema. It checks the declared properties only: unknown properties are ignored, so a
/// model-supplied tenant id is never read. Supported keywords are those produced by <see cref="AiSchemaField"/>.
/// </summary>
public static class AiSchemaValidator
{
    public static IReadOnlyList<string> Validate(JsonObject schema, JsonNode? instance)
    {
        var errors = new List<string>();
        var arguments = instance as JsonObject ?? new JsonObject();
        if (schema["required"] is JsonArray required)
        {
            foreach (var name in required.Select(item => item!.GetValue<string>()))
            {
                if (arguments[name] is null)
                {
                    errors.Add($"{name} is required.");
                }
            }
        }

        if (schema["properties"] is JsonObject properties)
        {
            foreach (var (name, definition) in properties)
            {
                if (arguments[name] is { } value && definition is JsonObject fieldSchema)
                {
                    ValidateValue(name, fieldSchema, value, errors);
                }
            }
        }

        return errors;
    }

    /// <summary>The required properties that are absent.</summary>
    public static IReadOnlyList<string> MissingArguments(JsonObject schema, JsonNode? instance)
    {
        var arguments = instance as JsonObject ?? new JsonObject();
        if (schema["required"] is not JsonArray required)
        {
            return [];
        }

        return required.Select(item => item!.GetValue<string>()).Where(name => arguments[name] is null).ToList();
    }

    private static void ValidateValue(string name, JsonObject schema, JsonNode value, List<string> errors)
    {
        var type = schema["type"]?.GetValue<string>();
        if (!MatchesType(type, value))
        {
            errors.Add($"{name} must be of type {type}.");
            return;
        }

        switch (type)
        {
            case "string":
                ValidateString(name, schema, value.GetValue<string>(), errors);
                break;
            case "integer" or "number":
                ValidateRange(name, schema, value.GetValue<decimal>(), errors);
                break;
            case "array":
                ValidateArray(name, schema, value, errors);
                break;
        }
    }

    private static void ValidateString(string name, JsonObject schema, string text, List<string> errors)
    {
        if (schema["maxLength"] is { } maxLength && text.Length > maxLength.GetValue<int>())
        {
            errors.Add($"{name} exceeds the maximum length.");
        }

        if (schema["enum"] is JsonArray allowed && !allowed.Any(item => item!.GetValue<string>() == text))
        {
            errors.Add($"{name} has a value that is not allowed.");
        }

        if (schema["format"]?.GetValue<string>() is { } format && !MatchesFormat(format, text))
        {
            errors.Add($"{name} must match the {format} format.");
        }
    }

    private static void ValidateRange(string name, JsonObject schema, decimal number, List<string> errors)
    {
        if (Bound(schema["minimum"]) is { } minimum && number < minimum)
        {
            errors.Add($"{name} is below the minimum ({minimum.ToString(CultureInfo.InvariantCulture)}).");
        }

        if (Bound(schema["maximum"]) is { } maximum && number > maximum)
        {
            errors.Add($"{name} exceeds the maximum ({maximum.ToString(CultureInfo.InvariantCulture)}).");
        }
    }

    /// <summary>A numeric bound, whatever CLR type the schema node holds.</summary>
    private static decimal? Bound(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<decimal>(out var number) ? number
        : node is JsonValue integer && integer.TryGetValue<int>(out var whole) ? whole
        : node is JsonValue longInteger && longInteger.TryGetValue<long>(out var longWhole) ? longWhole
        : node is JsonValue real && real.TryGetValue<double>(out var floating) ? (decimal)floating
        : null;

    private static void ValidateArray(string name, JsonObject schema, JsonNode value, List<string> errors)
    {
        var array = value.AsArray();
        if (schema["maxItems"] is { } maxItems && array.Count > maxItems.GetValue<int>())
        {
            errors.Add($"{name} contains too many items.");
        }

        if (schema["items"] is JsonObject itemSchema)
        {
            for (var index = 0; index < array.Count; index++)
            {
                ValidateItem($"{name}[{index}]", itemSchema, array[index], errors);
            }
        }
    }

    private static void ValidateItem(string name, JsonObject itemSchema, JsonNode? item, List<string> errors)
    {
        if (item is not JsonObject)
        {
            errors.Add($"{name} must be an object.");
            return;
        }

        var nested = itemSchema.DeepClone().AsObject();
        errors.AddRange(Validate(nested, item));
    }

    private static bool MatchesType(string? type, JsonNode value) => type switch
    {
        "string" => value is JsonValue json && json.TryGetValue<string>(out _),
        "integer" => value is JsonValue json && json.TryGetValue<decimal>(out var number) && decimal.Truncate(number) == number,
        "number" => value is JsonValue json && json.TryGetValue<decimal>(out _),
        "boolean" => value is JsonValue json && json.TryGetValue<bool>(out _),
        "array" => value is JsonArray,
        "object" => value is JsonObject,
        _ => false,
    };

    private static bool MatchesFormat(string format, string text) => format switch
    {
        "uuid" => Guid.TryParse(text, out _),
        "date" => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        _ => true,
    };
}
