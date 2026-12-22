using System.Globalization;
using System.Resources;

namespace Dif.Common.AiHarness.Client.Texts;

/// <summary>
/// The package texts of the AI screens: <c>Resources/AiTexts.resx</c> (French, the neutral culture) and <c>AiTexts.en.resx</c>. Resolution order:
/// the host resources, the package resource of the culture, then the neutral French (the fallback of the resource manager).
/// </summary>
public sealed class AiTexts : IAiTexts
{
    /// <summary>The base name of the embedded resource of the package.</summary>
    public const string BaseName = "Dif.Common.AiHarness.Client.Resources.AiTexts";

    private static readonly ResourceManager _packageResources = new(BaseName, typeof(AiTexts).Assembly);

    private readonly AiClientTextOptions _options;

    public AiTexts(AiClientTextOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    /// <summary>The package resource manager (also used by the tests that check the key sets of the cultures).</summary>
    public static ResourceManager PackageResources => _packageResources;

    public string this[string key] => Get(key, CultureInfo.CurrentUICulture);

    public string Get(string key, CultureInfo culture)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(culture);
        foreach (var resources in _options.AdditionalResources)
        {
            var hostText = resources.GetString(key, culture);
            if (hostText is not null)
            {
                return hostText;
            }
        }

        return _packageResources.GetString(key, culture) ?? key;
    }

    public string Format(string key, params object?[] arguments) =>
        string.Format(CultureInfo.CurrentUICulture, Get(key, CultureInfo.CurrentUICulture), arguments);
}
