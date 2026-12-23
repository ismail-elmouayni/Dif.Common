namespace Dif.Common.Emailing.Domain;

using FluentResults;

/// <summary>Shape rules and normalization of an email address. The normalized form is trimmed and lower-case.</summary>
public static class EmailAddress
{
    public const int MaxLength = 256;

    /// <summary>Returns the normalized address, or an error tagged with <paramref name="propertyName"/>. The message never repeats the value.</summary>
    public static Result<string> Normalize(string? email, string propertyName = "Email")
    {
        var value = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (value.Length == 0 || value.Length > MaxLength || value.Any(char.IsWhiteSpace))
        {
            return Invalid(propertyName);
        }

        var at = value.IndexOf('@');
        if (at <= 0 || at != value.LastIndexOf('@') || at == value.Length - 1)
        {
            return Invalid(propertyName);
        }

        var domain = value[(at + 1)..];
        return !domain.Contains('.') || domain.StartsWith('.') || domain.EndsWith('.')
            ? Invalid(propertyName)
            : Result.Ok(value);
    }

    private static Result<string> Invalid(string propertyName) =>
        Result.Fail<string>(new Error("A valid email address is required.").WithMetadata(EmailingErrors.PropertyNameKey, propertyName));
}
