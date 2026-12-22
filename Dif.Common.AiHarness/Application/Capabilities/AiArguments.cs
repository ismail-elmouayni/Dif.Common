using System.Globalization;
using System.Text.Json.Nodes;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// Typed reader over the model's arguments. Only the names a capability declares are read, so an extra field such as a model-supplied tenant id is
/// ignored. A missing or malformed value raises <see cref="AiArgumentException"/>.
/// </summary>
public sealed class AiArguments(JsonNode? node)
{
    private readonly JsonObject _object = node as JsonObject ?? [];

    public Guid Uuid(string name) =>
        OptionalUuid(name) ?? throw Missing(name);

    public Guid? OptionalUuid(string name)
    {
        var text = OptionalText(name);
        if (text is null)
        {
            return null;
        }

        return Guid.TryParse(text, out var value)
            ? value
            : throw new AiArgumentException(name, $"{name} must be a valid identifier.");
    }

    public string Text(string name) =>
        OptionalText(name) ?? throw Missing(name);

    public string? OptionalText(string name, int maxLength = 500)
    {
        if (!_object.TryGetPropertyValue(name, out var value) || value is null)
        {
            return null;
        }

        if (value is not JsonValue jsonValue || !jsonValue.TryGetValue<string>(out var text))
        {
            throw new AiArgumentException(name, $"{name} must be a text.");
        }

        return text.Length > maxLength ? text[..maxLength] : text;
    }

    public DateOnly Date(string name) =>
        OptionalDate(name) ?? throw Missing(name);

    public DateOnly? OptionalDate(string name)
    {
        var text = OptionalText(name, maxLength: 10);
        if (text is null)
        {
            return null;
        }

        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new AiArgumentException(name, $"{name} must be a date in the yyyy-MM-dd format.");
    }

    /// <summary>An integer clamped to the range. The clamp is how page sizes are capped.</summary>
    public int OptionalInt(string name, int defaultValue, int minimum, int maximum)
    {
        var number = OptionalNumber(name);
        if (number is null)
        {
            return defaultValue;
        }

        var whole = (int)Math.Truncate(number.Value);
        return Math.Clamp(whole, minimum, maximum);
    }

    public decimal? OptionalDecimal(string name)
    {
        var number = OptionalNumber(name);
        return number is null ? null : (decimal)number.Value;
    }

    public bool OptionalFlag(string name, bool defaultValue)
    {
        if (!_object.TryGetPropertyValue(name, out var value) || value is null)
        {
            return defaultValue;
        }

        return value is JsonValue jsonValue && jsonValue.TryGetValue<bool>(out var flag)
            ? flag
            : throw new AiArgumentException(name, $"{name} must be a boolean.");
    }

    public TEnum? OptionalEnum<TEnum>(string name)
        where TEnum : struct, Enum
    {
        var text = OptionalText(name, maxLength: 64);
        if (text is null)
        {
            return null;
        }

        return Enum.TryParse<TEnum>(text, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : throw new AiArgumentException(name, $"{name} has an unknown value.");
    }

    public IReadOnlyList<AiArguments> Items(string name)
    {
        if (!_object.TryGetPropertyValue(name, out var value) || value is null)
        {
            throw Missing(name);
        }

        return value is JsonArray array
            ? array.Select(item => new AiArguments(item)).ToList()
            : throw new AiArgumentException(name, $"{name} must be a list.");
    }

    private double? OptionalNumber(string name)
    {
        if (!_object.TryGetPropertyValue(name, out var value) || value is null)
        {
            return null;
        }

        return value is JsonValue jsonValue && jsonValue.TryGetValue<double>(out var number)
            ? number
            : throw new AiArgumentException(name, $"{name} must be a number.");
    }

    private static AiArgumentException Missing(string name) =>
        new(name, $"{name} is required.");
}
