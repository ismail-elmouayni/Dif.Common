using CommunityToolkit.Mvvm.ComponentModel;
using Dif.Common.AiHarness.Client.Texts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The common base of the AI ViewModels: the texts, the failure texts of the harness results and the change notification. Every ViewModel is
/// plain <c>net8.0</c>: no MAUI and no ASP.NET type, so the Blazor components and the MAUI pages bind the same state.
/// </summary>
public abstract class AiViewModelBase : ObservableObject
{
    protected AiViewModelBase(IAiTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        Texts = texts;
    }

    protected IAiTexts Texts { get; }

    protected string Text(string key) => Texts[key];

    protected string Format(string key, params object?[] arguments) => Texts.Format(key, arguments);

    /// <summary>The text of a host-extensible label (a family, a capability, a review code); the bare value when no text is defined for it.</summary>
    protected string Label(string prefix, string value)
    {
        var key = $"{prefix}.{value}";
        var text = Texts[key];
        return text == key ? value : text;
    }

    /// <summary>The text of a failed call: the unreachable text when no answer came, else the server's safe message, else the fallback.</summary>
    protected string Failure<T>(AiApiResult<T> result, string unreachableKey, string fallbackKey) =>
        result.IsUnreachable ? Text(unreachableKey) : result.Message ?? Text(fallbackKey);

    /// <summary>The text of a failed call without payload. See <see cref="Failure{T}(AiApiResult{T}, string, string)"/>.</summary>
    protected string Failure(AiApiResult result, string unreachableKey, string fallbackKey) =>
        result.IsUnreachable ? Text(unreachableKey) : result.Message ?? Text(fallbackKey);

    /// <summary>The first message of a field of a 400 response, matched without regard to the case of the field name.</summary>
    protected static string? FieldError(IReadOnlyDictionary<string, string[]> fieldErrors, string field)
    {
        foreach (var pair in fieldErrors)
        {
            if (string.Equals(pair.Key, field, StringComparison.OrdinalIgnoreCase) && pair.Value.Length > 0)
            {
                return pair.Value[0];
            }
        }

        return null;
    }

    /// <summary>Raises the change notification of every property (an empty name is the "all properties" notification of INotifyPropertyChanged).</summary>
    protected virtual void Refresh() => OnPropertyChanged(string.Empty);
}
