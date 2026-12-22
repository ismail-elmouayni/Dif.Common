using System.Globalization;
using Dif.Common.AiHarness.Client.Texts;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

/// <summary>
/// The texts of the ViewModel tests: a key resolves to itself, so an assertion reads the key the ViewModel chose. Overrides give a key a text,
/// for the tests that check a label resolves through the texts. A formatted key shows its arguments after a bar.
/// </summary>
public sealed class AiKeyTexts : IAiTexts
{
    private readonly Dictionary<string, string> _overrides = new(StringComparer.Ordinal);

    public AiKeyTexts WithText(string key, string text)
    {
        _overrides[key] = text;
        return this;
    }

    public string this[string key] => _overrides.TryGetValue(key, out var text) ? text : key;

    public string Get(string key, CultureInfo culture) => this[key];

    public string Format(string key, params object?[] arguments) =>
        arguments.Length == 0 ? this[key] : $"{this[key]}|{string.Join('|', arguments.Select(argument => argument?.ToString()))}";
}
