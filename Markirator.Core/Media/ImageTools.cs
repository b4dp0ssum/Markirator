using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Markirator.Core.Media;

internal static class ImageTools
{
    /// <summary>
    /// Loads an image, downscaling it to fit within the specified dimensions.
    /// Only downscales; preserves the aspect ratio.
    /// </summary>
    internal static Image<Rgb24> LoadResized(string imagePath, int maxWidth, int maxHeight)
    {
        var image = Image.Load<Rgb24>(imagePath);

        if (maxWidth <= 0 || maxHeight <= 0)
            return image;

        var ratio = Math.Min((double)maxWidth / image.Width, (double)maxHeight / image.Height);
        if (ratio >= 1.0)
            return image;

        var width = Math.Max(1, (int)(image.Width * ratio));
        var height = Math.Max(1, (int)(image.Height * ratio));

        image.Mutate(x => x.Resize(width, height));

        return image;
    }

    internal static byte[] ToJpegBytes(Image<Rgb24> image)
    {
        using var stream = new MemoryStream();
        image.Save(stream, new JpegEncoder());
        return stream.ToArray();
    }
}
