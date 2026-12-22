using System.Text.RegularExpressions;
using Dif.Common.AiHarness.Application.Options;

namespace Dif.Common.AiHarness.Application.Chat;

/// <summary>
/// The guidance given to the model. It is not an enforcement: the executor decides every call and never reads the model's text. The skeleton and the
/// generic rules are English defaults in <see cref="AiPromptOptions"/>; the persona, the tenant noun, the rules and the skeleton come from the host.
/// </summary>
public static class AiSystemPrompt
{
    private const int _tenantNameMaxLength = 120;

    private static readonly Regex _tokens = new(@"\{(persona|tenantNoun|tenant|provider|rights|rules)\}", RegexOptions.CultureInvariant);

    public static string Build(AiPromptOptions options, string tenantName, string providerName, IEnumerable<string> delegationLines)
    {
        ArgumentNullException.ThrowIfNull(options);
        var rights = string.Join(Environment.NewLine, delegationLines.Select(line => $"- {line}"));
        var rules = string.Join(Environment.NewLine, options.GenericRules.Concat(options.Rules).Select(rule => $"- {rule}"));
        var tenant = SanitizeTenantName(tenantName, options.TenantNoun);
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["persona"] = options.Persona,
            ["tenantNoun"] = options.TenantNoun,
            ["tenant"] = tenant,
            ["provider"] = providerName,
            ["rights"] = rights,
            ["rules"] = rules,
        };

        // One pass: a value inserted for one token is never read as a token again.
        return _tokens.Replace(options.Template ?? AiPromptOptions.DefaultTemplate, match => values[match.Groups[1].Value]);
    }

    /// <summary>The name is written inside quotes in the prompt, so control characters and quotes are removed and the length is capped.</summary>
    private static string SanitizeTenantName(string? tenantName, string fallback)
    {
        var cleaned = new string((tenantName ?? string.Empty)
            .Where(character => !char.IsControl(character) && character is not ('"' or '`'))
            .Take(_tenantNameMaxLength)
            .ToArray())
            .Trim();
        return cleaned.Length == 0 ? fallback : cleaned;
    }
}
