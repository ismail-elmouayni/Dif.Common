using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>Reads the sources of the screens and the resource files of the client: the keys the components reference, and the keys each culture has.</summary>
public sealed class AiTextKeysFixture
{
    private static readonly Regex _keyLiteral = new(@"(?:Texts\[|Texts\.Format\(|TextOr\(|Texts\.TextOr\()""([A-Za-z][\w.]*)""", RegexOptions.Compiled);

    private readonly string _packageRoot;

    public AiTextKeysFixture([CallerFilePath] string testFile = "")
    {
        // Components/AiTextKeysFixture.cs -> Dif.Common.AiHarness.Front.Tests -> the package root.
        _packageRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(testFile)!, "..", ".."));
    }

    /// <summary>Every key literal the Razor and C# sources of the screens pass to the texts (dynamic keys are built from a prefix and are checked by the client tests).</summary>
    public IReadOnlyList<string> KeysReferencedByScreens()
    {
        var root = Path.Combine(_packageRoot, "Dif.Common.AiHarness.Web");
        return Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".razor", StringComparison.Ordinal) || file.EndsWith(".cs", StringComparison.Ordinal))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(file => _keyLiteral.Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The keys of one resource file of the client (<c>AiTexts.resx</c> for French, <c>AiTexts.en.resx</c> for English).</summary>
    public IReadOnlyList<string> ResourceKeys(string fileName)
    {
        var path = Path.Combine(_packageRoot, "Dif.Common.AiHarness.Client", "Resources", fileName);
        return XDocument.Load(path).Root!
            .Elements("data")
            .Select(element => element.Attribute("name")!.Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToList();
    }
}
