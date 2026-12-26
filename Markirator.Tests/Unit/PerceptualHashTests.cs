using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Media.PerceptualHash;
using Markirator.Core.UseCases.Tools.ImageGrouping;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Markirator.Tests.Unit;

[TestFixture]
public class PerceptualHashTests
{
    private string _folder = null!;
    private readonly DctImagePerceptualHasher _hasher = new();

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"markirator_phash_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task RepeatedHashing_ReturnsSame64BitValue()
    {
        // Arrange
        using var image = BuildImage();
        var path = Path.Combine(_folder, "sample.png");
        await image.SaveAsPngAsync(path);

        // Act
        var first = await _hasher.Compute(path, CancellationToken.None);
        var second = await _hasher.Compute(path, CancellationToken.None);

        // Assert
        Assert.That(second, Is.EqualTo(first));
        Assert.That(first, Is.Not.Zero);
    }

    [TestCase("resize")]
    [TestCase("jpeg")]
    [TestCase("brightness")]
    [TestCase("small-edit")]
    public async Task SlightlyModifiedImage_RemainsWithinDefaultDistance(string modification)
    {
        // Arrange
        using var original = BuildImage();
        var source = Path.Combine(_folder, "original.png");
        await original.SaveAsPngAsync(source);
        using var modified = original.Clone();
        if (modification == "resize")
            modified.Mutate(x => x.Resize(160, 120));
        if (modification == "brightness")
            modified.Mutate(x => x.Brightness(1.05f));
        if (modification == "small-edit")
            for (var y = 5; y < 15; y++)
                for (var x = 5; x < 15; x++)
                    modified[x, y] = Color.White;
        var target = Path.Combine(_folder, modification == "jpeg" ? "modified.jpg" : "modified.png");
        if (modification == "jpeg")
            await modified.SaveAsJpegAsync(target, new JpegEncoder { Quality = 55 });
        else
            await modified.SaveAsPngAsync(target);

        // Act
        var before = await _hasher.Compute(source, CancellationToken.None);
        var after = await _hasher.Compute(target, CancellationToken.None);

        // Assert
        Assert.That(PerceptualHashGrouping.Distance(before, after), Is.LessThanOrEqualTo(6),
            $"Expected the {modification} variant to be a near-copy candidate.");
    }

    [Test]
    public async Task ExifOrientation_MatchesTheDisplayedImage()
    {
        // Arrange
        using var original = BuildImage();
        var source = Path.Combine(_folder, "source.png");
        await original.SaveAsPngAsync(source);
        using var rotated = original.Clone(x => x.Rotate(RotateMode.Rotate90));
        rotated.Metadata.ExifProfile = new ExifProfile();
        rotated.Metadata.ExifProfile.SetValue(ExifTag.Orientation, (ushort)8);
        var target = Path.Combine(_folder, "rotated.png");
        await rotated.SaveAsPngAsync(target);

        // Act
        var before = await _hasher.Compute(source, CancellationToken.None);
        var after = await _hasher.Compute(target, CancellationToken.None);

        // Assert
        Assert.That(after, Is.EqualTo(before));
    }

    [Test]
    public async Task DifferentImageStructure_IsOutsideDefaultDistance()
    {
        // Arrange
        using var original = BuildImage();
        using var other = new Image<Rgba32>(320, 240);
        var random = new Random(217);
        for (var y = 0; y < other.Height; y++)
            for (var x = 0; x < other.Width; x++)
                other[x, y] = new Rgba32((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
        var firstPath = Path.Combine(_folder, "first.png");
        var otherPath = Path.Combine(_folder, "other.png");
        await original.SaveAsPngAsync(firstPath);
        await other.SaveAsPngAsync(otherPath);

        // Act
        var first = await _hasher.Compute(firstPath, CancellationToken.None);
        var second = await _hasher.Compute(otherPath, CancellationToken.None);

        // Assert
        Assert.That(PerceptualHashGrouping.Distance(first, second), Is.GreaterThan(6));
    }

    [Test]
    public async Task TransparentImage_MatchesWhiteCompositedVersion()
    {
        // Arrange
        using var transparent = new Image<Rgba32>(96, 96, Color.Transparent);
        using var opaque = new Image<Rgba32>(96, 96, Color.White);
        for (var y = 20; y < 76; y++)
            for (var x = 24; x < 60; x++)
            {
                transparent[x, y] = Color.Black;
                opaque[x, y] = Color.Black;
            }
        var source = Path.Combine(_folder, "transparent.png");
        var target = Path.Combine(_folder, "opaque.png");
        await transparent.SaveAsPngAsync(source);
        await opaque.SaveAsPngAsync(target);

        // Act
        var first = await _hasher.Compute(source, CancellationToken.None);
        var second = await _hasher.Compute(target, CancellationToken.None);

        // Assert
        Assert.That(PerceptualHashGrouping.Distance(first, second), Is.LessThanOrEqualTo(2));
    }

    [Test]
    public void CanceledHashing_ThrowsBeforeReadingFile()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        AsyncTestDelegate action = () => _hasher.Compute(Path.Combine(_folder, "missing.png"), cts.Token);

        // Assert
        Assert.CatchAsync<OperationCanceledException>(action);
    }

    [TestCase(0UL)]
    [TestCase(ulong.MaxValue)]
    [TestCase(0x8000000000000000UL)]
    public void PersistedHash_RoundTripsAllBitsAndInvalidatesOnInputs(ulong hash)
    {
        // Arrange
        var saved = PerceptualImageHash.Build(Guid.NewGuid(), "v1", 10, 20, hash);

        // Act
        var restored = saved.TryRead("v1", 10, 20);

        // Assert
        Assert.That(restored, Is.EqualTo(hash));
        Assert.That(saved.TryRead("v2", 10, 20), Is.Null);
        Assert.That(saved.TryRead("v1", 11, 20), Is.Null);
        Assert.That(saved.TryRead("v1", 10, 21), Is.Null);
    }

    [TestCase("")]
    [TestCase("FFFFFFFFFFFFFFFFF")]
    [TestCase("ZZZZZZZZZZZZZZZZ")]
    public void CorruptCachedHash_IsCacheMiss(string value)
    {
        // Arrange
        var saved = PerceptualImageHash.Build(Guid.NewGuid(), "v1", 1, 2, 0);
        saved.HashHex = value;

        // Act
        var restored = saved.TryRead("v1", 1, 2);

        // Assert
        Assert.That(restored, Is.Null);
    }

    private static Image<Rgba32> BuildImage()
    {
        var image = new Image<Rgba32>(320, 240);
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
            {
                var value = (byte)(100 + 50 * Math.Sin(x / 33d) * Math.Cos(y / 27d));
                image[x, y] = new Rgba32(value, (byte)(50 + y / 2), (byte)(60 + x / 3));
                if ((x - 90) * (x - 90) + (y - 100) * (y - 100) < 40 * 40)
                    image[x, y] = new Rgba32(220, 180, 90);
                if (x > 190 && x < 280 && y > 130 && y < 210)
                    image[x, y] = new Rgba32(20, 50, 80);
            }
        return image;
    }
}
