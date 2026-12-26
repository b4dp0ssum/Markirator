using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Inference.Clip;
using Markirator.Core.UseCases.Tools.Clip;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Markirator.Tests.Unit;

[TestFixture]
public class ClipGroupingTests
{
    [Test]
    public void DistinctDirections_GroupSimilarVectorsAndKeepEveryImage()
    {
        // Arrange
        float[][] vectors = [[10, 0], [1, 0.01f], [0, 10], [0.01f, 1]];

        // Act
        var groups = SphericalKMeans.Group(vectors, 2, CancellationToken.None);

        // Assert
        Assert.That(groups, Has.Length.EqualTo(2));
        Assert.That(groups.Any(g => g.ToHashSet().SetEquals([0, 1])), Is.True);
        Assert.That(groups.Any(g => g.ToHashSet().SetEquals([2, 3])), Is.True);
        Assert.That(groups.SelectMany(g => g), Is.EquivalentTo(Enumerable.Range(0, 4)));
    }

    [Test]
    public void IdenticalImages_DoNotCreateEmptyOrArbitraryGroups()
    {
        // Arrange
        float[][] vectors = [[1, 2], [2, 4], [3, 6]];

        // Act
        var groups = SphericalKMeans.Group(vectors, 10, CancellationToken.None);

        // Assert
        Assert.That(groups, Has.Length.EqualTo(1));
        Assert.That(groups.Single(), Is.EquivalentTo(new[] { 0, 1, 2 }));
    }

    [Test]
    public void RepeatedGrouping_ReturnsDeterministicAssignments()
    {
        // Arrange
        float[][] vectors = [[1, 0], [0, 1], [-1, 0], [0, -1], [1, 1]];

        // Act
        var first = SphericalKMeans.Group(vectors, 3, CancellationToken.None);
        var second = SphericalKMeans.Group(vectors, 3, CancellationToken.None);

        // Assert
        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void EmptyInput_ReturnsNoGroups()
    {
        // Arrange
        float[][] vectors = [];

        // Act
        var result = SphericalKMeans.Group(vectors, 2, CancellationToken.None);

        // Assert
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void CanceledGrouping_ThrowsCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        TestDelegate action = () => SphericalKMeans.Group([[1, 0]], 1, cts.Token);

        // Assert
        Assert.Throws<OperationCanceledException>(action);
    }

    [TestCase(0f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    public void InvalidVector_RejectsUnusableEmbeddings(float value)
    {
        // Arrange
        float[] vector = [value, 0];

        // Act
        TestDelegate action = () => ClipVectors.Normalize(vector);

        // Assert
        Assert.Throws<InvalidDataException>(action);
    }

    [Test]
    public void CenterCrop_UsesRgbClipNormalizationWithoutStretching()
    {
        // Arrange
        using var image = new Image<Rgb24>(448, 224);
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
                image[x, y] = x < 112 ? new Rgb24(255, 0, 0)
                    : x >= 336 ? new Rgb24(0, 0, 255) : new Rgb24(0, 255, 0);

        // Act
        var tensor = ClipImagePreprocessor.Prepare(image);

        // Assert
        Assert.That(tensor.Dimensions.ToArray(), Is.EqualTo(new[] { 1, 3, 224, 224 }));
        foreach (var x in new[] { 0, 112, 223 })
        {
            Assert.That(tensor[0, 0, 112, x], Is.EqualTo(-0.48145466f / 0.26862954f).Within(1e-5));
            Assert.That(tensor[0, 1, 112, x], Is.EqualTo((1 - 0.4578275f) / 0.26130258f).Within(1e-5));
            Assert.That(tensor[0, 2, 112, x], Is.EqualTo(-0.40821073f / 0.27577711f).Within(1e-5));
        }
    }

    [Test]
    public void CachedEmbedding_RoundTripsAndInvalidatesOnModelOrFileChanges()
    {
        // Arrange
        var vector = new float[512];
        vector[0] = 3;
        vector[1] = 4;
        var saved = ClipEmbedding.Build(Guid.NewGuid(), "model-v1", 100, 200, vector);

        // Act
        var restored = saved.TryRead("model-v1", 100, 200);

        // Assert
        Assert.That(restored![0], Is.EqualTo(0.6f).Within(1e-6));
        Assert.That(restored[1], Is.EqualTo(0.8f).Within(1e-6));
        Assert.That(saved.TryRead("model-v2", 100, 200), Is.Null);
        Assert.That(saved.TryRead("model-v1", 101, 200), Is.Null);
        Assert.That(saved.TryRead("model-v1", 100, 201), Is.Null);
    }

    [Test]
    public void CorruptCachedEmbedding_IsTreatedAsCacheMiss()
    {
        // Arrange
        var saved = ClipEmbedding.Build(Guid.NewGuid(), "model", 1, 2, new float[512]);

        // Act
        var result = saved.TryRead("model", 1, 2);

        // Assert
        Assert.That(result, Is.Null);
    }
}
