using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Markirator.Core.Inference.Clip;

internal static class ClipImagePreprocessor
{
    // OpenAI CLIP ViT-B/32: RGB, shortest edge 224, center crop, NCHW.
    // Changing preprocessing must invalidate persisted embeddings.
    public const string Version = "clip-vit-b32-rgb-224-v1";
    public const int ImageSize = 224;

    public static DenseTensor<float> Prepare(Image<Rgb24> image)
    {
        image.Mutate(x => x.AutoOrient());
        var shortest = Math.Min(image.Width, image.Height);
        var width = Math.Max(ImageSize, (int)((long)image.Width * ImageSize / shortest));
        var height = Math.Max(ImageSize, (int)((long)image.Height * ImageSize / shortest));

        image.Mutate(x => x.Resize(width, height, KnownResamplers.Bicubic)
            .Crop(new Rectangle((width - ImageSize) / 2, (height - ImageSize) / 2, ImageSize, ImageSize)));

        var tensor = new DenseTensor<float>([1, 3, ImageSize, ImageSize]);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < ImageSize; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < ImageSize; x++)
                {
                    var pixel = row[x];
                    tensor[0, 0, y, x] = (pixel.R / 255f - 0.48145466f) / 0.26862954f;
                    tensor[0, 1, y, x] = (pixel.G / 255f - 0.4578275f) / 0.26130258f;
                    tensor[0, 2, y, x] = (pixel.B / 255f - 0.40821073f) / 0.27577711f;
                }
            }
        });
        return tensor;
    }
}
