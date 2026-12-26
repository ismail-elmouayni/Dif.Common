namespace Dif.Common.TextResolution;

using System.Globalization;
using System.Text;

/// <summary>Folds text to a comparable form: lower case, no diacritics, ligatures and special letters expanded ("Cœur" gives "coeur").</summary>
public static class TextNormalizer
{
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var builder = new StringBuilder(text.Length + 8);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var lower = char.ToLowerInvariant(character);
            _ = lower switch
            {
                'œ' => builder.Append("oe"),
                'æ' => builder.Append("ae"),
                'ß' => builder.Append("ss"),
                'ø' => builder.Append('o'),
                'ł' => builder.Append('l'),
                _ => builder.Append(lower),
            };
        }

        return builder.ToString();
    }
}
