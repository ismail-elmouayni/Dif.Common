namespace Dif.Common.Auth.Contracts.Texts;

/// <summary>
/// The texts of the accounts screens and answers. A key resolves through the resources of the host first, then those of the package, then the
/// neutral French. A missing key is shown as the key itself, never as an empty text.
/// </summary>
public interface IAuthTexts
{
    string this[string key] { get; }

    /// <summary>The text of a key with its placeholders filled (<see cref="string.Format(string, object?[])"/>).</summary>
    string Format(string key, params object?[] arguments);
}
