using Dif.Common.ResultExtensions.Errors;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>
/// Input rules of a pasted API key. They reject only what is obviously not a key (empty, spaces or line breaks, too long); the provider's answer to
/// the model listing is the real check. The key is never part of a message.
/// </summary>
public static class AiApiKeyRules
{
    public const int MaxLength = 512;
    private const int _minLength = 8;

    /// <summary>Trims the key and returns it, or a validation error on the <c>apiKey</c> property.</summary>
    public static Result<string> Normalize(string? apiKey)
    {
        var trimmed = apiKey?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return Result.Fail<string>(Invalid("The API key is required."));
        }

        if (trimmed.Length > MaxLength)
        {
            return Result.Fail<string>(Invalid($"The API key cannot exceed {MaxLength} characters."));
        }

        if (trimmed.Any(char.IsWhiteSpace))
        {
            return Result.Fail<string>(Invalid("The API key cannot contain spaces or line breaks: copy it again."));
        }

        if (trimmed.Length < _minLength)
        {
            return Result.Fail<string>(Invalid("The API key is too short: copy the complete key from the provider's site."));
        }

        return Result.Ok(trimmed);
    }

    private static ValidationError Invalid(string message) => new(message, "apiKey");
}
