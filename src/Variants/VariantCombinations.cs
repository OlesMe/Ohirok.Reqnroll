namespace Ohirok.Variants;

/// <summary>One value of a dimension: a variant tag, or a row of a table of variants with several columns.</summary>
internal sealed class VariantChoice(IReadOnlyList<KeyValuePair<string, string>> cells, IReadOnlyList<Gherkin.Ast.Tag> tags, Gherkin.Ast.Location location)
{
    public IReadOnlyList<KeyValuePair<string, string>> Cells { get; } = cells;
    public IReadOnlyList<Gherkin.Ast.Tag> Tags { get; } = tags;
    public Gherkin.Ast.Location Location { get; } = location;

    public string Description => string.Join(", ", Cells.Select(c => $"{c.Key}: {c.Value}"));
}

/// <summary>
/// The combinations of the values of several dimensions, as the index of the value in each. The result depends on the
/// input only, so every build generates the same tests.
/// </summary>
internal static class VariantCombinations
{
    /// <param name="sizes">How many values each dimension has.</param>
    /// <param name="exclusions">For each exclusion and each dimension, which values it matches; null for a dimension it
    /// does not mention. A combination that an exclusion matches in every dimension it mentions is left out.</param>
    public static IReadOnlyList<int[]> All(int[] sizes, IReadOnlyList<bool[]?[]> exclusions)
    {
        var result = new List<int[]>();
        Extend(new int[sizes.Length], 0);
        return result;

        void Extend(int[] combination, int dimension)
        {
            if (dimension == sizes.Length)
            {
                if (!IsExcluded(combination, exclusions)) result.Add([.. combination]);
                return;
            }

            for (var value = 0; value < sizes[dimension]; value++)
            {
                combination[dimension] = value;
                Extend(combination, dimension + 1);
            }
        }
    }

    /// <summary>Combinations in which every pair of values of two dimensions occurs, unless the exclusions make it impossible.</summary>
    public static IReadOnlyList<int[]> Pairwise(int[] sizes, IReadOnlyList<bool[]?[]> exclusions)
    {
        if (sizes.Length < 3) return All(sizes, exclusions);

        var covered = new HashSet<(int, int, int, int)>();
        var used = sizes.Select(size => new int[size]).ToArray();
        var result = new List<int[]>();
        for (var first = 0; first < sizes.Length; first++)
            for (var second = first + 1; second < sizes.Length; second++)
                for (var firstValue = 0; firstValue < sizes[first]; firstValue++)
                    for (var secondValue = 0; secondValue < sizes[second]; secondValue++)
                    {
                        if (covered.Contains((first, firstValue, second, secondValue))) continue;

                        var combination = sizes.Select(_ => Unset).ToArray();
                        combination[first] = firstValue;
                        combination[second] = secondValue;
                        if (IsExcluded(combination, exclusions) || !Complete(combination)) continue;

                        result.Add(combination);
                        for (var dimension = 0; dimension < sizes.Length; dimension++) used[dimension][combination[dimension]]++;
                        for (var left = 0; left < sizes.Length; left++)
                            for (var right = left + 1; right < sizes.Length; right++)
                                covered.Add((left, combination[left], right, combination[right]));
                    }

        return [.. result.OrderBy(c => c, Comparer<int[]>.Create(CompareCombinations))];

        // Fills the open dimension that can cover the most new pairs next, with the value that covers them, and among
        // equal ones with the value used least so far. Goes back when an exclusion leaves no way on.
        bool Complete(int[] combination)
        {
            if (!combination.Contains(Unset)) return true;

            var (open, _) = Enumerable.Range(0, sizes.Length).Where(d => combination[d] == Unset)
                .Select(d => (Dimension: d, Pairs: Enumerable.Range(0, sizes[d]).Max(v => NewPairs(combination, d, v))))
                .OrderByDescending(d => d.Pairs).First();
            foreach (var value in Enumerable.Range(0, sizes[open]).OrderByDescending(v => NewPairs(combination, open, v)).ThenBy(v => used[open][v]))
            {
                combination[open] = value;
                if (!IsExcluded(combination, exclusions) && Complete(combination)) return true;
            }

            combination[open] = Unset;
            return false;
        }

        int NewPairs(int[] combination, int dimension, int value)
            => Enumerable.Range(0, sizes.Length).Count(other => other != dimension && combination[other] != Unset
                && !covered.Contains(other < dimension
                    ? (other, combination[other], dimension, value)
                    : (dimension, value, other, combination[other])));
    }

    private const int Unset = -1;

    private static bool IsExcluded(int[] combination, IReadOnlyList<bool[]?[]> exclusions)
        => exclusions.Any(exclusion => exclusion
            .Select((values, dimension) => values is null || (combination[dimension] != Unset && values[combination[dimension]]))
            .All(matches => matches));

    private static int CompareCombinations(int[] left, int[] right)
        => left.Zip(right, (l, r) => l.CompareTo(r)).FirstOrDefault(c => c != 0);
}
