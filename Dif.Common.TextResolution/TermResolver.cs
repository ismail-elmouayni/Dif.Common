namespace Dif.Common.TextResolution;

using System.Text.RegularExpressions;

/// <summary>A canonical value and all the ways to write it, in any language. Terms may have several words.</summary>
/// <param name="NotNear">Words that change what the terms describe: near one of them (two words at most), a mention is ignored.</param>
public sealed record TermEntry(string Label, IReadOnlyList<string> Terms, IReadOnlyList<string>? NotNear = null);

/// <param name="ReservedWords">Words never read as a misspelled term, such as names that look like one.</param>
/// <param name="OneErrorFrom">Shortest word read with one error; below, a typo looks too much like another word.</param>
/// <param name="TwoErrorsFrom">Shortest word read with two errors.</param>
public sealed record TermResolverOptions(IReadOnlyCollection<string>? ReservedWords = null, int OneErrorFrom = 6, int TwoErrorsFrom = 9);

/// <param name="Index">Position in the folded text (<see cref="TextNormalizer.Fold"/>).</param>
/// <param name="Misspelled">The text is close to a term, not equal to it.</param>
public sealed record TermMatch(string Label, int Index, int Length, bool Misspelled);

/// <summary>
/// Finds the terms of a vocabulary in free text. Whole words only; the longest term wins ("bleu marine" before "bleu"). A word that is no
/// term may still match one with a typo: same first letter, long enough, not reserved, and a single closest label. Immutable, thread safe.
/// </summary>
public sealed partial class TermResolver
{
    private const int _nearWords = 2;

    private readonly Dictionary<string, Entry> _exact = new(StringComparer.Ordinal);
    private readonly Dictionary<char, List<(string Term, Entry Entry)>> _fuzzy = [];
    private readonly HashSet<string> _known;
    private readonly TermResolverOptions _options;
    private readonly int _longest;

    /// <exception cref="ArgumentException">Two labels share a term, or a term has no letter or digit.</exception>
    public TermResolver(IEnumerable<TermEntry> entries, TermResolverOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _options = options ?? new TermResolverOptions();
        _known = (_options.ReservedWords ?? []).SelectMany(WordsOf).ToHashSet(StringComparer.Ordinal);
        foreach (var source in entries)
        {
            var entry = new Entry(source.Label, (source.NotNear ?? []).SelectMany(WordsOf).ToHashSet(StringComparer.Ordinal));
            foreach (var term in source.Terms)
            {
                var words = WordsOf(term);
                if (words.Count == 0)
                {
                    throw new ArgumentException($"The term \"{term}\" of \"{source.Label}\" has no letter or digit.", nameof(entries));
                }

                var key = string.Join(' ', words);
                if (_exact.TryGetValue(key, out var other) && other.Label != entry.Label)
                {
                    throw new ArgumentException($"The term \"{term}\" belongs to both \"{other.Label}\" and \"{entry.Label}\".", nameof(entries));
                }

                _longest = Math.Max(_longest, words.Count);
                _known.UnionWith(words);
                if (_exact.TryAdd(key, entry) && words.Count == 1 && key.Length >= _options.OneErrorFrom)
                {
                    if (!_fuzzy.TryGetValue(key[0], out var sameLetter))
                    {
                        _fuzzy[key[0]] = sameLetter = [];
                    }

                    sameLetter.Add((key, entry));
                }
            }
        }
    }

    /// <summary>Mentions in reading order; they never overlap.</summary>
    public IReadOnlyList<TermMatch> Find(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var words = Word().Matches(TextNormalizer.Fold(text));
        var found = new List<TermMatch>();
        for (var start = 0; start < words.Count; start++)
        {
            var (entry, count, misspelled) = At(words, start);
            if (entry is null)
            {
                continue;
            }

            var last = words[start + count - 1];
            if (!IsNear(words, start, count, entry.NotNear))
            {
                found.Add(new TermMatch(entry.Label, words[start].Index, last.Index + last.Length - words[start].Index, misspelled));
            }

            start += count - 1;
        }

        return found;
    }

    private (Entry? Entry, int Count, bool Misspelled) At(MatchCollection words, int start)
    {
        for (var count = Math.Min(_longest, words.Count - start); count > 0; count--)
        {
            var key = count == 1 ? words[start].Value : string.Join(' ', Enumerable.Range(start, count).Select(index => words[index].Value));
            if (_exact.TryGetValue(key, out var entry))
            {
                return (entry, count, false);
            }
        }

        return (Closest(words[start].Value), 1, true);
    }

    private Entry? Closest(string word)
    {
        if (word.Length < _options.OneErrorFrom || _known.Contains(word) || !_fuzzy.TryGetValue(word[0], out var candidates))
        {
            return null;
        }

        var best = (word.Length >= _options.TwoErrorsFrom ? 2 : 1) + 1;
        Entry? closest = null;
        foreach (var (term, entry) in candidates)
        {
            if (Math.Abs(term.Length - word.Length) > best)
            {
                continue;
            }

            var distance = EditDistance.Between(word, term);
            if (distance < best)
            {
                (best, closest) = (distance, entry);
            }
            else if (distance == best && closest is not null && closest.Label != entry.Label)
            {
                closest = null;
            }
        }

        return closest;
    }

    private static bool IsNear(MatchCollection words, int start, int count, HashSet<string> contexts)
    {
        if (contexts.Count == 0)
        {
            return false;
        }

        var end = Math.Min(words.Count - 1, start + count - 1 + _nearWords);
        for (var index = Math.Max(0, start - _nearWords); index <= end; index++)
        {
            if ((index < start || index >= start + count) && contexts.Contains(words[index].Value))
            {
                return true;
            }
        }

        return false;
    }

    private static List<string> WordsOf(string text) => Word().Matches(TextNormalizer.Fold(text)).Select(match => match.Value).ToList();

    private sealed record Entry(string Label, HashSet<string> NotNear);

    [GeneratedRegex(@"[\p{L}\p{Nd}]+", RegexOptions.CultureInvariant)]
    private static partial Regex Word();
}
