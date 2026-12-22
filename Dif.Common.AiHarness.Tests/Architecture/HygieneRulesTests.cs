using System.Text.RegularExpressions;

namespace Dif.Common.AiHarness.Tests.Architecture;

/// <summary>The package carries no accounting vocabulary, never logs an API key, and keeps its French and English texts in step.</summary>
public sealed class HygieneRulesTests(HarnessArchitectureFixture architecture) : IClassFixture<HarnessArchitectureFixture>
{
    /// <summary>Accounting words that must not appear in the generic package. Comments and the test projects are not scanned.</summary>
    private const string _accountingWords = @"\b(invoices?|bookkeeping|accounting|comptab\w*|facture\w*|bilan|PCG|TVA|VAT|plan comptable|journal entry|general ledger)\b";

    [Fact]
    public void Sources_WhenScanned_ShouldNotUseAccountingWords_AC1_4()
    {
        var violations = HarnessArchitectureFixture.Violations(architecture.ProductionSourceLines(), _accountingWords, RegexOptions.IgnoreCase);

        Assert.Empty(violations);
    }

    [Fact]
    public void Sources_WhenScanned_ShouldNotLogAnApiKey_AC3_2()
    {
        var violations = HarnessArchitectureFixture.Violations(
            architecture.ProductionSourceLines().Where(line => line.Text.Contains("Log", StringComparison.Ordinal)),
            @"apikey|api_key",
            RegexOptions.IgnoreCase);

        Assert.Empty(violations);
    }

    [Fact]
    public void ProviderHttp_WhenScanned_ShouldNotInstallALoggingHandler_AC3_2()
    {
        var violations = HarnessArchitectureFixture.Violations(
            architecture.PackageFolderLines("Providers"),
            @"Logging(Handler|Http)|HttpLogging|LoggingHttp",
            RegexOptions.IgnoreCase);

        Assert.Empty(violations);
    }

    [Fact]
    public void ServerTexts_WhenCompared_ShouldHaveTheSameKeysInFrenchAndEnglish_AC7_4()
    {
        var french = HarnessArchitectureFixture.ResourceKeys("Dif.Common.AiHarness/Resources/ServerTexts.resx");
        var english = HarnessArchitectureFixture.ResourceKeys("Dif.Common.AiHarness/Resources/ServerTexts.en.resx");

        Assert.Multiple(
            () => Assert.Empty(french.Except(english)),
            () => Assert.Empty(english.Except(french)));
    }

    [Fact]
    public void ClientTexts_WhenCompared_ShouldHaveTheSameKeysInFrenchAndEnglish_AC7_4()
    {
        var french = HarnessArchitectureFixture.ResourceKeys("Dif.Common.AiHarness.Client/Resources/AiTexts.resx");
        var english = HarnessArchitectureFixture.ResourceKeys("Dif.Common.AiHarness.Client/Resources/AiTexts.en.resx");

        Assert.Multiple(
            () => Assert.Empty(french.Except(english)),
            () => Assert.Empty(english.Except(french)));
    }

    /// <summary>A text node with letters between two tags, or a label, title, placeholder or alt literal: the UI text that must come from IAiTexts.</summary>
    private const string _literalUiText = @">[^<>@{}]*[A-Za-z]{2}[^<>@{}]*<|\b(aria-label|title|placeholder|alt)=""[^""@]*[A-Za-z]{2}[^""@]*""";

    [Fact]
    public void Razor_WhenScanned_ShouldNotCarryLiteralUiText_AC7_4()
    {
        var violations = HarnessArchitectureFixture.Violations(architecture.RazorMarkupLines("Dif.Common.AiHarness.Web"), _literalUiText);

        Assert.Empty(violations);
    }

    [Fact]
    public void Razor_WhenTheRuleIsAppliedToKnownLiterals_ShouldFlagThem_AC7_4()
    {
        var sample = new[]
        {
            new SourceLine("sample.razor", 1, "<p>Fermer la fenêtre</p>"),
            new SourceLine("sample.razor", 2, "<button aria-label=\"Close\">@Texts[\"common.close\"]</button>"),
            new SourceLine("sample.razor", 3, "<span>@Texts[\"local.card.title\"]</span>"),
        };

        var violations = HarnessArchitectureFixture.Violations(sample, _literalUiText);

        Assert.Equal(2, violations.Count);
    }
}
