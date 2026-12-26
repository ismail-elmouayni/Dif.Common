namespace Dif.Common.TextResolution;

/// <summary>
/// Optimal string alignment distance (restricted Damerau-Levenshtein): an insertion, a deletion, a substitution or a swap of two
/// neighbouring letters costs one, so "micheal" is one error away from "michael".
/// </summary>
public static class EditDistance
{
    public static int Between(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        var beforePrevious = new int[right.Length + 1];
        var previous = Enumerable.Range(0, right.Length + 1).ToArray();
        var current = new int[right.Length + 1];
        for (var row = 1; row <= left.Length; row++)
        {
            current[0] = row;
            for (var column = 1; column <= right.Length; column++)
            {
                var cost = left[row - 1] == right[column - 1] ? 0 : 1;
                var best = Math.Min(Math.Min(current[column - 1] + 1, previous[column] + 1), previous[column - 1] + cost);
                if (row > 1 && column > 1 && left[row - 1] == right[column - 2] && left[row - 2] == right[column - 1])
                {
                    best = Math.Min(best, beforePrevious[column - 2] + 1);
                }

                current[column] = best;
            }

            (beforePrevious, previous, current) = (previous, current, beforePrevious);
        }

        return previous[right.Length];
    }

    /// <summary>True when the distance is at most <paramref name="maximum"/>; the length gap alone can rule it out.</summary>
    public static bool IsWithin(string left, string right, int maximum) =>
        Math.Abs(left.Length - right.Length) <= maximum && Between(left, right) <= maximum;
}
