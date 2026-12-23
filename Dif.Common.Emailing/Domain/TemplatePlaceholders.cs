namespace Dif.Common.Emailing.Domain;

using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using FluentResults;

/// <summary>
/// The <c>{{key}}</c> syntax. A single left-to-right pass: a substituted value is never scanned again, so a value that contains
/// placeholder text is inserted literally. Anything that is not a complete, well-formed key is rejected, never kept as text.
/// </summary>
internal static partial class TemplatePlaceholders
{
    private const string _open = "{{";
    private const string _close = "}}";

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();

    public static bool IsValidKey(string key) => KeyPattern().IsMatch(key);

    /// <summary>The keys referenced by <paramref name="text"/>, in order of appearance (duplicates kept).</summary>
    public static Result<IReadOnlyList<string>> Scan(string text)
    {
        var keys = new List<string>();
        var position = 0;
        while (true)
        {
            var open = text.IndexOf(_open, position, StringComparison.Ordinal);
            if (open < 0)
            {
                return Result.Ok<IReadOnlyList<string>>(keys);
            }

            var close = text.IndexOf(_close, open + _open.Length, StringComparison.Ordinal);
            if (close < 0)
            {
                return Result.Fail<IReadOnlyList<string>>(Malformed());
            }

            var key = text[(open + _open.Length)..close];
            if (!IsValidKey(key))
            {
                return Result.Fail<IReadOnlyList<string>>(Malformed());
            }

            keys.Add(key);
            position = close + _close.Length;
        }
    }

    /// <summary>Substitutes every placeholder once. Missing keys fail; values are HTML-encoded when <paramref name="htmlEncode"/> is set.</summary>
    public static Result<string> Substitute(string text, IReadOnlyDictionary<string, string> values, bool htmlEncode)
    {
        var output = new StringBuilder(text.Length);
        var position = 0;
        while (true)
        {
            var open = text.IndexOf(_open, position, StringComparison.Ordinal);
            if (open < 0)
            {
                output.Append(text, position, text.Length - position);
                return Result.Ok(output.ToString());
            }

            var close = text.IndexOf(_close, open + _open.Length, StringComparison.Ordinal);
            if (close < 0)
            {
                return Result.Fail<string>(Malformed());
            }

            var key = text[(open + _open.Length)..close];
            if (!IsValidKey(key))
            {
                return Result.Fail<string>(Malformed());
            }

            if (!values.TryGetValue(key, out var value))
            {
                return Result.Fail<string>(EmailingErrors.Problem(EmailingErrors.KeyMissing, $"The value for '{key}' is missing."));
            }

            output.Append(text, position, open - position);
            output.Append(htmlEncode ? WebUtility.HtmlEncode(value) : value);
            position = close + _close.Length;
        }
    }

    private static FluentResults.Error Malformed() =>
        EmailingErrors.Problem(EmailingErrors.PlaceholderMalformed, "A placeholder is not a complete {{key}} with a valid name.");
}
