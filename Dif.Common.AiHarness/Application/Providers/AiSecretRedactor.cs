namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>Masks secrets (API keys) in any text that may reach a log or a diagnostic. Empty secrets are ignored.</summary>
public static class AiSecretRedactor
{
    public const string Mask = "[redacted]";

    public static string Redact(string? text, params string?[] secrets)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        var result = text;
        foreach (var secret in secrets)
        {
            if (!string.IsNullOrEmpty(secret))
            {
                result = result.Replace(secret, Mask, StringComparison.Ordinal);
            }
        }

        return result;
    }
}
