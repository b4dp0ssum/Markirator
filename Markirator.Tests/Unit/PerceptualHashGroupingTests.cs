using Markirator.Core.UseCases.Tools.ImageGrouping;

namespace Markirator.Tests.Unit;

[TestFixture]
public class PerceptualHashGroupingTests
{
    [Test]
    public void ZeroThreshold_GroupsEqualHashesAndKeepsSingleImages()
    {
        // Arrange
        ulong[] hashes = [0, ulong.MaxValue, 0, ulong.MaxValue, 42];

        // Act
        var groups = PerceptualHashGrouping.Group(hashes, 0, CancellationToken.None);

        // Assert
        Assert.That(groups.Select(g => g.Indices), Is.EqualTo(new[] { new[] { 0, 2 }, new[] { 1, 3 }, new[] { 4 } }));
        Assert.That(groups.All(g => g.MaximumDistance == 0), Is.True);
    }

    [Test]
    public void SimilarityChain_DoesNotMergeEndpointsOutsideThreshold()
    {
        // Arrange
        // Both 0 and 3 are one bit from 1, but are two bits apart from each other.
        ulong[] hashes = [1, 0, 3, 3];

        // Act
        var groups = PerceptualHashGrouping.Group(hashes, 1, CancellationToken.None);

        // Assert
        Assert.That(groups.Select(g => g.Indices), Is.EqualTo(new[] { new[] { 0, 1 }, new[] { 2, 3 } }));
        Assert.That(groups.Select(g => g.MaximumDistance), Is.EqualTo(new[] { 1, 0 }));
    }

    [TestCase(0)]
    [TestCase(6)]
    [TestCase(16)]
    [TestCase(64)]
    public void RandomHashes_KeepEveryImageAndRespectEveryPair(int threshold)
    {
        // Arrange
        var random = new Random(412);
        var hashes = Enumerable.Range(0, 200).Select(_ => unchecked((ulong)random.NextInt64())).ToArray();
        hashes[100] = hashes[0];

        // Act
        var first = PerceptualHashGrouping.Group(hashes, threshold, CancellationToken.None);
        var second = PerceptualHashGrouping.Group(hashes, threshold, CancellationToken.None);

        // Assert
        Assert.That(first.SelectMany(g => g.Indices), Is.EquivalentTo(Enumerable.Range(0, hashes.Length)));
        Assert.That(second.Select(g => g.Indices), Is.EqualTo(first.Select(g => g.Indices)));
        foreach (var group in first)
        {
            var distances = group.Indices.SelectMany(i => group.Indices.Select(j =>
                PerceptualHashGrouping.Distance(hashes[i], hashes[j]))).ToArray();
            Assert.That(distances.Max(), Is.LessThanOrEqualTo(threshold));
            Assert.That(group.MaximumDistance, Is.EqualTo(distances.Max()));
        }
    }

    [Test]
    public void BitDistance_CountsHighAndLowBits()
    {
        // Arrange
        const ulong first = 0;
        const ulong last = ulong.MaxValue;

        // Act
        var maximum = PerceptualHashGrouping.Distance(first, last);
        var single = PerceptualHashGrouping.Distance(first, 1UL << 63);

        // Assert
        Assert.That(maximum, Is.EqualTo(64));
        Assert.That(single, Is.EqualTo(1));
    }

    [TestCase(0)]
    [TestCase(4)]
    [TestCase(8)]
    public void HashTreeCandidateSearch_MatchesExhaustiveGrouping(int threshold)
    {
        // Arrange
        var random = new Random(813);
        var bytes = new byte[8];
        var hashes = new List<ulong>();
        for (var c = 0; c < 8; c++)
        {
            random.NextBytes(bytes);
            var center = BitConverter.ToUInt64(bytes);
            for (var i = 0; i < 30; i++)
            {
                var hash = center;
                for (var bit = 0; bit < i % 9; bit++)
                    hash ^= 1UL << random.Next(64);
                hashes.Add(hash);
            }
        }
        var input = hashes.ToArray();
        random.Shuffle(input);

        // Act
        var actual = PerceptualHashGrouping.Group(input, threshold, CancellationToken.None);
        var expected = ExhaustiveGrouping(input, threshold);

        // Assert
        Assert.That(actual.Select(g => g.Indices), Is.EqualTo(expected));
    }

    [Test]
    public void EmptyInput_ReturnsNoGroups()
    {
        // Arrange
        ulong[] hashes = [];

        // Act
        var groups = PerceptualHashGrouping.Group(hashes, 6, CancellationToken.None);

        // Assert
        Assert.That(groups, Is.Empty);
    }

    [TestCase(-1)]
    [TestCase(65)]
    public void InvalidThreshold_ThrowsArgumentError(int threshold)
    {
        // Arrange
        ulong[] hashes = [0, 1];

        // Act
        TestDelegate action = () => PerceptualHashGrouping.Group(hashes, threshold, CancellationToken.None);

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(action);
    }

    [Test]
    public void CanceledGrouping_DoesNotReturnPartialGroups()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        TestDelegate action = () => PerceptualHashGrouping.Group([0, 1], 6, cts.Token);

        // Assert
        Assert.Throws<OperationCanceledException>(action);
    }

    private static int[][] ExhaustiveGrouping(ulong[] hashes, int threshold)
    {
        var groups = new List<List<int>>();
        var known = new Dictionary<ulong, int>();
        for (var i = 0; i < hashes.Length; i++)
        {
            if (!known.TryGetValue(hashes[i], out var selected))
            {
                selected = Enumerable.Range(0, groups.Count)
                    .OrderBy(g => PerceptualHashGrouping.Distance(hashes[i], hashes[groups[g][0]]))
                    .ThenBy(g => g)
                    .Where(g => groups[g].All(j => PerceptualHashGrouping.Distance(hashes[i], hashes[j]) <= threshold))
                    .DefaultIfEmpty(-1).First();
                if (selected < 0)
                {
                    selected = groups.Count;
                    groups.Add([]);
                }
                known.Add(hashes[i], selected);
            }
            groups[selected].Add(i);
        }
        return [.. groups.OrderByDescending(g => g.Count).ThenBy(g => g[0]).Select(g => g.ToArray())];
    }
}
