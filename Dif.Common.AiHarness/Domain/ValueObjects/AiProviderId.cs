using System.Text.RegularExpressions;

namespace Dif.Common.AiHarness.Domain.ValueObjects;

/// <summary>
/// Identifier of a provider (Claude, OpenAI, Gemini, a local engine, an external MCP client, or a provider added by the host). Case-insensitive.
/// The host chooses the identifier of its own providers; the package does not own a closed list.
/// </summary>
public readonly record struct AiProviderId
{
    private static readonly Regex _pattern = new("^[A-Za-z][A-Za-z0-9_-]{1,31}$", RegexOptions.CultureInvariant);

    public static readonly AiProviderId Anthropic = new("Anthropic");
    public static readonly AiProviderId OpenAI = new("OpenAI");
    public static readonly AiProviderId Gemini = new("Gemini");

    /// <summary>Reserved identifier of the external MCP client pseudo-provider (never listed as a model provider).</summary>
    public static readonly AiProviderId ExternalMcp = new("ExternalMcp");

    private readonly string _value;

    public AiProviderId(string value)
    {
        if (string.IsNullOrEmpty(value) || !_pattern.IsMatch(value))
        {
            throw new ArgumentException("A provider identifier starts with a letter and holds 2 to 32 letters, digits, '_' or '-'.", nameof(value));
        }

        _value = value;
    }

    /// <summary>The identifier as written on the wire.</summary>
    public string Value => _value ?? string.Empty;

    public static bool TryParse(string? value, out AiProviderId id)
    {
        if (!string.IsNullOrEmpty(value) && _pattern.IsMatch(value))
        {
            id = new AiProviderId(value);
            return true;
        }

        id = default;
        return false;
    }

    public bool Equals(AiProviderId other) =>
        string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    public override string ToString() => Value;
}
