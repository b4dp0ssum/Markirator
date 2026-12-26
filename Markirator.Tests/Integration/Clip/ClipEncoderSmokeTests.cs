using Markirator.Core.Inference.Clip;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Markirator.Tests.Integration.Clip;

[TestFixture]
public class ClipEncoderSmokeTests
{
    [Test, Explicit("Set MARKIRATOR_CLIP_MODEL_PATH to an installed CLIP ViT-B/32 vision_model.onnx.")]
    public async Task RealVisionEncoder_ReturnsDeterministicNormalizedImageEmbeddings()
    {
        // Arrange
        var model = Environment.GetEnvironmentVariable("MARKIRATOR_CLIP_MODEL_PATH");
        Assert.That(model, Is.Not.Null.And.Not.Empty);
        var path = Path.Combine(Path.GetTempPath(), $"markirator_clip_smoke_{Guid.NewGuid():N}.png");
        using var image = new Image<Rgb24>(320, 240, new Rgb24(80, 140, 200));
        await image.SaveAsPngAsync(path);
        using var encoder = new ClipImageEncoder();
        try
        {
            // Act
            await encoder.Load(model!, CancellationToken.None);
            var first = await encoder.Encode(path, CancellationToken.None);
            var second = await encoder.Encode(path, CancellationToken.None);

            // Assert
            Assert.That(first, Has.Length.EqualTo(512));
            Assert.That(first.All(float.IsFinite), Is.True);
            Assert.That(first.Sum(x => (double)x * x), Is.EqualTo(1).Within(1e-5));
            Assert.That(ClipVectors.Dot(first, second), Is.EqualTo(1).Within(1e-5));
            Assert.That(encoder.ModelKey, Does.StartWith(ClipImagePreprocessor.Version + ":"));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
