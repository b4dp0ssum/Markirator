using Avalonia.Media.Imaging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Markirator.ScreenshotTests;

internal static class ScreenshotCapture
{
    public static void Save(
        Bitmap frame,
        string fileName,
        Rectangle? crop = null,
        Rgba32? outlineColor = null)
    {
        using var stream = new MemoryStream();
        frame.Save(stream);
        stream.Position = 0;
        using var image = Image.Load<Rgba32>(stream);

        if (crop is { } rectangle)
            image.Mutate(context => context.Crop(rectangle));

        if (outlineColor is { } expectedColor)
        {
            Assert.That(image[0, image.Height / 2], Is.EqualTo(expectedColor),
                "The rendered frame must contain the dialog outline, not the previous background frame.");
            Assert.That(image[image.Width - 1, image.Height / 2], Is.EqualTo(expectedColor));
        }

        Assert.That(CountSampleColors(image), Is.GreaterThan(16), "The screenshot must not be blank.");

        string path = Path.Combine(AppContext.BaseDirectory, "screenshots", fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        image.SaveAsPng(path);

        TestContext.AddTestAttachment(path, "Application UI with synthetic demo data");
        TestContext.Progress.WriteLine($"Screenshot: {path}");
    }

    private static int CountSampleColors(Image<Rgba32> image)
    {
        var colors = new HashSet<Rgba32>();
        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < accessor.Height; y += 8)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < row.Length; x += 8)
                    colors.Add(row[x]);
            }
        });

        return colors.Count;
    }
}
