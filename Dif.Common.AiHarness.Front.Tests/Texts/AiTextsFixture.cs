using System.Resources;
using Dif.Common.AiHarness.Client.Texts;

namespace Dif.Common.AiHarness.Front.Tests.Texts;

/// <summary>Owns the host resource of the texts tests and the construction of the texts service.</summary>
public sealed class AiTextsFixture
{
    /// <summary>The text of <c>common.close</c> in the test host resource (it replaces the package text).</summary>
    public const string HostCloseText = "Fermer le panneau (hôte)";

    /// <summary>A host resource with one key, <c>common.close</c>, as a host application would register it.</summary>
    public static readonly ResourceManager HostResources =
        new("Dif.Common.AiHarness.Front.Tests.Texts.HostTexts", typeof(AiTextsFixture).Assembly);

    public static readonly System.Globalization.CultureInfo French = System.Globalization.CultureInfo.GetCultureInfo("fr");

    public static readonly System.Globalization.CultureInfo English = System.Globalization.CultureInfo.GetCultureInfo("en");

    /// <summary>The texts service with the host options of the scenario.</summary>
    public IAiTexts CreateTexts(Action<AiClientTextOptions>? configure = null)
    {
        var options = new AiClientTextOptions();
        configure?.Invoke(options);
        return new AiTexts(options);
    }

    /// <summary>The package resource manager, for the key sets of the two shipped cultures.</summary>
    public ResourceManager PackageResources => AiTexts.PackageResources;

    /// <summary>The keys of one culture of the package resource (the neutral file for the invariant culture).</summary>
    public HashSet<string> KeysOf(System.Globalization.CultureInfo culture)
    {
        var set = PackageResources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)
            ?? throw new InvalidOperationException($"No resource set for {culture.Name}.");
        return set.Cast<System.Collections.DictionaryEntry>().Select(entry => (string)entry.Key).ToHashSet(StringComparer.Ordinal);
    }
}
