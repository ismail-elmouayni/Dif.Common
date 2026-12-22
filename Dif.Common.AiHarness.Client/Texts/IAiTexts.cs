using System.Globalization;

namespace Dif.Common.AiHarness.Client.Texts;

/// <summary>
/// The texts of the AI screens and view models. A key resolves in the current UI culture through the host resources first, then the package
/// resources, then the neutral French. A missing key is shown as the key itself, never as an empty text.
/// </summary>
public interface IAiTexts
{
    /// <summary>The text of a key in the current UI culture.</summary>
    string this[string key] { get; }

    /// <summary>The text of a key in an explicit culture.</summary>
    string Get(string key, CultureInfo culture);

    /// <summary>The text of a key in the current UI culture, with the placeholders of the text filled (<see cref="string.Format(string, object?[])"/>).</summary>
    string Format(string key, params object?[] arguments);
}
