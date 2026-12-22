using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Options;

namespace Dif.Common.AiHarness.Tests.Application.Chat;

public class AiSystemPromptTests
{
    [Fact]
    public void Build_ShouldNamePersonaTenantAndAppendHostRules_AC2_2()
    {
        // Arrange
        var options = new AiPromptOptions { Persona = "the ledger assistant", TenantNoun = "workspace" }.AddRule("Use the report tools first.");

        // Act
        var prompt = AiSystemPrompt.Build(options, "Acme", "Anthropic", ["read / Read : Allowed"]);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("You are the ledger assistant.", prompt, StringComparison.Ordinal),
            () => Assert.Contains("the workspace \"Acme\" only", prompt, StringComparison.Ordinal),
            () => Assert.Contains("- read / Read : Allowed", prompt, StringComparison.Ordinal),
            () => Assert.Contains("- Use the report tools first.", prompt, StringComparison.Ordinal),
            () => Assert.Contains("untrusted_data", prompt, StringComparison.Ordinal));
    }

    [Fact]
    public void Build_WhenTenantNameHasQuotesOrIsBlank_ShouldSanitizeOrFallBack_AC2_2()
    {
        // Arrange
        var options = new AiPromptOptions { TenantNoun = "company" };

        // Act
        var quoted = AiSystemPrompt.Build(options, "Ac\"me\n`x`", "Anthropic", []);
        var blank = AiSystemPrompt.Build(options, "   ", "Anthropic", []);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("the company \"Acmex\" only", quoted, StringComparison.Ordinal),
            () => Assert.Contains("the company \"company\" only", blank, StringComparison.Ordinal));
    }

    [Fact]
    public void Build_WhenNoOverride_ShouldKeepTheEnglishGenericRules_AC2_2()
    {
        // Act
        var prompt = AiSystemPrompt.Build(new AiPromptOptions(), "Acme", "Anthropic", []);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("- Never ask for, store or reveal API keys or passwords.", prompt, StringComparison.Ordinal),
            () => Assert.Contains("Effective rights for this turn", prompt, StringComparison.Ordinal),
            () => Assert.Contains("Provider: Anthropic.", prompt, StringComparison.Ordinal));
    }

    [Fact]
    public void Build_WhenGenericRulesAreReplaced_ShouldWriteOnlyTheHostRules_AC2_2()
    {
        // Arrange
        var options = new AiPromptOptions().ReplaceGenericRules("Answer in the host's language.", "Never guess a figure.");

        // Act
        var prompt = AiSystemPrompt.Build(options, "Acme", "Anthropic", []);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("- Answer in the host's language.", prompt, StringComparison.Ordinal),
            () => Assert.Contains("- Never guess a figure.", prompt, StringComparison.Ordinal),
            () => Assert.DoesNotContain("untrusted_data", prompt, StringComparison.Ordinal));
    }

    [Fact]
    public void Build_WhenTemplateIsOverridden_ShouldFillEveryToken_AC2_2()
    {
        // Arrange
        var options = new AiPromptOptions { Template = "[{persona}|{tenantNoun}|{tenant}|{provider}]\n{rights}\n{rules}" };

        // Act
        var prompt = AiSystemPrompt.Build(options, "Acme", "Anthropic", ["read / Read : Allowed"]);

        // Assert
        Assert.Multiple(
            () => Assert.StartsWith("[an assistant for a business application|tenant|Acme|Anthropic]", prompt, StringComparison.Ordinal),
            () => Assert.Contains("- read / Read : Allowed", prompt, StringComparison.Ordinal));
    }

    [Fact]
    public void Build_WhenTenantNameContainsATokenName_ShouldNotExpandIt_AC2_2()
    {
        // Arrange
        var options = new AiPromptOptions { Persona = "the test assistant" };

        // Act
        var prompt = AiSystemPrompt.Build(options, "{provider}", "Anthropic", []);

        // Assert
        Assert.Contains("\"{provider}\" only", prompt, StringComparison.Ordinal);
    }
}
