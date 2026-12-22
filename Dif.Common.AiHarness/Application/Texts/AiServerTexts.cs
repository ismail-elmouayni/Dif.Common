using System.Globalization;
using System.Resources;

namespace Dif.Common.AiHarness.Application.Texts;

/// <summary>
/// The human-readable server texts of the harness (notices stored in conversations, provider failure messages, MCP refusals, consent page, tool
/// errors, prompt rules). They come from <c>Resources/ServerTexts.resx</c> (French, the neutral culture) and <c>ServerTexts.en.resx</c>. A host replaces
/// or adds texts by registering its own <see cref="ResourceManager"/> through <c>AiHarnessOptions.Texts</c>; host resources are consulted first.
/// </summary>
public static class AiServerTexts
{
    /// <summary>The base name of the embedded resource of the package.</summary>
    public const string BaseName = "Dif.Common.AiHarness.Resources.ServerTexts";

    private static readonly ResourceManager _packageResources = new(BaseName, typeof(AiServerTexts).Assembly);

    private static IReadOnlyList<ResourceManager> _hostResources = [];

    private static CultureInfo _defaultCulture = new("fr");

    /// <summary>
    /// The culture of the server texts when no request culture applies (background work, MCP refusals that have no culture negotiation). Set from
    /// <c>AiHarnessOptions.DefaultCulture</c> by <c>AddAiHarness</c>; French by default.
    /// </summary>
    public static CultureInfo DefaultCulture => _defaultCulture;

    /// <summary>Registers the host resources consulted before the package ones (last registration replaces the previous list).</summary>
    public static void UseHostResources(IEnumerable<ResourceManager> resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        _hostResources = resources.ToList();
    }

    /// <summary>Sets the culture used when no request culture applies (see <see cref="DefaultCulture"/>).</summary>
    public static void UseDefaultCulture(string culture)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(culture);
        _defaultCulture = CultureInfo.GetCultureInfo(culture);
    }

    /// <summary>
    /// The text of a key in the given culture. Without an explicit culture, the current UI culture is used when a request culture is applied; when the
    /// current UI culture is the invariant one (no request culture), <see cref="DefaultCulture"/> is used. A culture that is not shipped falls back to
    /// French.
    /// </summary>
    public static string Get(string key, CultureInfo? culture = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var target = culture ?? AmbientCulture();
        foreach (var resources in _hostResources)
        {
            var hostText = resources.GetString(key, target);
            if (hostText is not null)
            {
                return hostText;
            }
        }

        return _packageResources.GetString(key, target)
            ?? throw new InvalidOperationException($"The server text '{key}' is missing from the package resources.");
    }

    private static CultureInfo AmbientCulture()
    {
        var current = CultureInfo.CurrentUICulture;
        return Equals(current, CultureInfo.InvariantCulture) ? _defaultCulture : current;
    }
}
