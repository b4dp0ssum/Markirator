using Markirator.Core.UseCases.Tools.Clip;

namespace Markirator.Tests.Unit;

[TestFixture]
public class HdbscanGroupingTests
{
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    public void SeparatedClouds_FindsTheirCountAndLeavesOutliersUngrouped(int cloudCount)
    {
        // Arrange
        var vectors = Clouds(cloudCount);
        vectors.Add(Enumerable.Repeat(-1f, cloudCount).ToArray());

        // Act
        var result = HdbscanGrouping.Group(vectors, 5, CancellationToken.None);

        // Assert
        Assert.That(result.Groups, Has.Length.EqualTo(cloudCount));
        for (var c = 0; c < cloudCount; c++)
            Assert.That(result.Groups.Any(g => g.ToHashSet().SetEquals(Enumerable.Range(c * 8, 8))), Is.True);
        Assert.That(result.Ungrouped, Is.EqualTo(new[] { cloudCount * 8 }));
        Assert.That(result.Groups.SelectMany(g => g).Concat(result.Ungrouped),
            Is.EquivalentTo(Enumerable.Range(0, vectors.Count)));
    }

    [Test]
    public void RepeatedGrouping_ReturnsDeterministicAssignmentsAndOrdering()
    {
        // Arrange
        var vectors = Clouds(3);

        // Act
        var first = HdbscanGrouping.Group(vectors, 5, CancellationToken.None);
        var second = HdbscanGrouping.Group(vectors, 5, CancellationToken.None);

        // Assert
        Assert.That(second.Groups, Is.EqualTo(first.Groups));
        Assert.That(second.Ungrouped, Is.EqualTo(first.Ungrouped));
    }

    [Test]
    public void IdenticalDirections_ReturnOneGroupWithoutInfiniteStability()
    {
        // Arrange
        float[][] vectors = [[1, 2], [2, 4], [3, 6], [4, 8], [5, 10]];

        // Act
        var result = HdbscanGrouping.Group(vectors, 5, CancellationToken.None);

        // Assert
        Assert.That(result.Groups, Has.Length.EqualTo(1));
        Assert.That(result.Groups.Single(), Is.EquivalentTo(Enumerable.Range(0, 5)));
        Assert.That(result.Ungrouped, Is.Empty);
    }

    [Test]
    public void DuplicateClouds_KeepDistinctGroupsAndNoise()
    {
        // Arrange
        float[][] vectors = [[1, 0], [1, 0], [1, 0], [1, 0], [0, 1], [0, 1], [0, 1], [0, 1], [-1, -1]];

        // Act
        var result = HdbscanGrouping.Group(vectors, 3, CancellationToken.None);

        // Assert
        Assert.That(result.Groups, Has.Length.EqualTo(2));
        Assert.That(result.Groups[0], Is.EqualTo(new[] { 0, 1, 2, 3 }));
        Assert.That(result.Groups[1], Is.EqualTo(new[] { 4, 5, 6, 7 }));
        Assert.That(result.Ungrouped, Is.EqualTo(new[] { 8 }));
    }

    [Test]
    public void UniformDistances_DoNotInventClusters()
    {
        // Arrange
        float[][] vectors = [[1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]];

        // Act
        var result = HdbscanGrouping.Group(vectors, 2, CancellationToken.None);

        // Assert
        Assert.That(result.Groups, Is.Empty);
        Assert.That(result.Ungrouped, Is.EqualTo(new[] { 0, 1, 2, 3 }));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(4)]
    public void TooFewImages_KeepEveryImageUngrouped(int count)
    {
        // Arrange
        var vectors = Enumerable.Range(0, count).Select(_ => new float[] { 1, 0 }).ToArray();

        // Act
        var result = HdbscanGrouping.Group(vectors, 5, CancellationToken.None);

        // Assert
        Assert.That(result.Groups, Is.Empty);
        Assert.That(result.Ungrouped, Is.EqualTo(Enumerable.Range(0, count)));
    }

    [Test]
    public void IncreasingMinimumSize_RejectsSmallGroups()
    {
        // Arrange
        var vectors = Clouds(2);

        // Act
        var result = HdbscanGrouping.Group(vectors, 9, CancellationToken.None);

        // Assert
        Assert.That(result.Groups, Is.Empty);
        Assert.That(result.Ungrouped, Has.Length.EqualTo(vectors.Count));
    }

    [Test]
    public void CanceledGrouping_ThrowsCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        TestDelegate action = () => HdbscanGrouping.Group(Clouds(2), 5, cts.Token);

        // Assert
        Assert.Throws<OperationCanceledException>(action);
    }

    [Test]
    public void CancelWhilePreparingEmbeddings_DoesNotPublishGroups()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var points = Clouds(2);
        var vectors = new CancelOnLastReadList(points, cts);

        // Act
        TestDelegate action = () => HdbscanGrouping.Group(vectors, 5, cts.Token);

        // Assert
        Assert.Throws<OperationCanceledException>(action);
    }

    [TestCase(0)]
    [TestCase(1)]
    public void InvalidMinimumGroupSize_ThrowsArgumentError(int minimum)
    {
        // Arrange
        var vectors = Clouds(2);

        // Act
        TestDelegate action = () => HdbscanGrouping.Group(vectors, minimum, CancellationToken.None);

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(action);
    }

    [Test]
    public void MismatchedDimensions_ThrowsArgumentError()
    {
        // Arrange
        float[][] vectors = [[1, 0], [1, 0, 0]];

        // Act
        TestDelegate action = () => HdbscanGrouping.Group(vectors, 2, CancellationToken.None);

        // Assert
        Assert.Throws<ArgumentException>(action);
    }

    private static List<float[]> Clouds(int count) =>
        Enumerable.Range(0, count).SelectMany(c => Enumerable.Range(0, 8).Select(i =>
            Enumerable.Range(0, count).Select(d => d == c ? 1f : (i - 3.5f) * 0.001f).ToArray())).ToList();

    private sealed class CancelOnLastReadList(List<float[]> points, CancellationTokenSource cts) : IReadOnlyList<float[]>
    {
        public int Count => points.Count;
        public float[] this[int index]
        {
            get
            {
                if (index == points.Count - 1)
                    cts.Cancel();
                return points[index];
            }
        }
        public IEnumerator<float[]> GetEnumerator() => points.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
