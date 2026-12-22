using System.Text.RegularExpressions;

namespace Dif.Common.AiHarness.Domain.ValueObjects;

/// <summary>
/// Family of capabilities (a business area the host declares, for example <c>Reading</c>). The host declares its families as static values;
/// the wire value is the name. The package does not own a list of families.
/// </summary>
public readonly record struct AiCapabilityFamily
{
    private static readonly Regex _pattern = new("^[A-Za-z][A-Za-z0-9_]{0,63}$", RegexOptions.CultureInvariant);

    private readonly string _name;

    public AiCapabilityFamily(string name)
    {
        if (string.IsNullOrEmpty(name) || !_pattern.IsMatch(name))
        {
            throw new ArgumentException("A family name starts with a letter and holds letters, digits or '_'.", nameof(name));
        }

        _name = name;
    }

    /// <summary>The family name as written on the wire.</summary>
    public string Name => _name ?? string.Empty;

    public static bool TryParse(string? name, out AiCapabilityFamily family)
    {
        if (!string.IsNullOrEmpty(name) && _pattern.IsMatch(name))
        {
            family = new AiCapabilityFamily(name);
            return true;
        }

        family = default;
        return false;
    }

    public bool Equals(AiCapabilityFamily other) =>
        string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Name);

    public override string ToString() => Name;
}
