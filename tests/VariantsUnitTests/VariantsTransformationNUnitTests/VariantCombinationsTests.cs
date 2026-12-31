using NUnit.Framework;
using Ohirok.Variants;

namespace VariantsTransformationNUnitTests;

/// <summary>Pairwise is checked by its meaning: every pair that the full set has is in the smaller one.</summary>
public class VariantCombinationsTests
{
    static bool[]?[] Exclusion(int[] sizes, params (int Dimension, int Value)[] values)
        => [.. sizes.Select((size, dimension) => values.Any(v => v.Dimension == dimension)
            ? Enumerable.Range(0, size).Select(value => values.Contains((dimension, value))).ToArray()
            : null)];

    static HashSet<(int, int, int, int)> Pairs(IEnumerable<int[]> combinations)
        => [.. from combination in combinations
               from left in Enumerable.Range(0, combination.Length)
               from right in Enumerable.Range(left + 1, combination.Length - left - 1)
               select (left, combination[left], right, combination[right])];

    [TestCase(new[] { 2, 2 })]
    [TestCase(new[] { 2, 2, 2 })]
    [TestCase(new[] { 3, 1, 4, 2 })]
    [TestCase(new[] { 3, 3, 3, 3 })]
    [TestCase(new[] { 5, 4, 3, 2, 2, 2 })]
    public void Every_pair_occurs(int[] sizes)
    {
        var pairwise = VariantCombinations.Pairwise(sizes, []);

        Assert.Multiple(() =>
        {
            Assert.That(Pairs(pairwise), Is.EquivalentTo(Pairs(VariantCombinations.All(sizes, []))));
            Assert.That(pairwise.Select(c => string.Join(",", c)), Is.Unique);
        });
    }

    [Test]
    public void Exclusions_are_respected_and_the_possible_pairs_still_occur()
    {
        int[] sizes = [3, 3, 3, 2];
        bool[]?[][] exclusions =
        [
            Exclusion(sizes, (0, 0), (1, 0)),
            Exclusion(sizes, (1, 1), (2, 1), (3, 0)),
            Exclusion(sizes, (0, 2), (2, 2)),
            // With the first one, the value 0 of the first dimension is left with the value 1 of the second only.
            Exclusion(sizes, (0, 0), (1, 2)),
        ];
        var all = VariantCombinations.All(sizes, exclusions);
        var pairwise = VariantCombinations.Pairwise(sizes, exclusions);

        Assert.Multiple(() =>
        {
            Assert.That(all, Has.Count.LessThan(54));
            Assert.That(pairwise.Select(c => string.Join(",", c)), Is.SubsetOf(all.Select(c => string.Join(",", c))));
            Assert.That(Pairs(pairwise), Is.EquivalentTo(Pairs(all)));
        });
    }

    [Test]
    public void Many_dimensions_stay_quick_and_small()
    {
        var sizes = Enumerable.Repeat(4, 12).ToArray();

        Assert.That(VariantCombinations.Pairwise(sizes, []), Has.Count.InRange(16, 35), "of 16.7 million");
    }
}
