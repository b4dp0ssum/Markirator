using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Markirator.ScreenshotTests;

internal static class DemoPreview
{
    public static void Save(string path)
    {
        // A deterministic, locally drawn illustration: no downloaded photos or private media.
        using var image = new Image<Rgba32>(1000, 700);
        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < row.Length; x++)
                    row[x] = GetPixel(x / 1000.0, y / 700.0);
            }
        });
        image.SaveAsPng(path);
    }

    private static Rgba32 GetPixel(double x, double y)
    {
        var color = Blend(new Rgba32(42, 63, 91), new Rgba32(243, 181, 120), y);
        double sunDistance = Math.Pow(x - 0.75, 2) + Math.Pow((y - 0.23) * 0.7, 2);
        if (sunDistance < 0.002)
            color = new Rgba32(255, 224, 159);

        double farRidge = 0.46 - 0.24 * Triangle(x, 0.3, 0.32) - 0.19 * Triangle(x, 0.65, 0.3);
        double nearRidge = 0.59 - 0.3 * Triangle(x, 0.1, 0.32) - 0.22 * Triangle(x, 0.92, 0.4);
        if (y > farRidge)
        {
            color = new Rgba32(92, 104, 119);
            if (y < farRidge + 0.045 && farRidge < 0.3)
                color = new Rgba32(224, 216, 199);
        }

        if (y > nearRidge)
            color = new Rgba32(48, 73, 82);

        if (y > 0.61)
        {
            color = Blend(new Rgba32(102, 153, 158), new Rgba32(29, 68, 87), (y - 0.61) / 0.39);
            if (Math.Abs(x - 0.75) < (y - 0.6) * 0.25 && Math.Sin(y * 420) > 0.4)
                color = new Rgba32(205, 179, 132);
        }

        double shore = 0.85 + 0.08 * Math.Sin(x * 7);
        if (y > shore)
            color = new Rgba32(30, 49, 48);

        return color;
    }

    private static double Triangle(double x, double center, double width)
    {
        return Math.Max(0, 1 - Math.Abs(x - center) / width);
    }

    private static Rgba32 Blend(Rgba32 from, Rgba32 to, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return new Rgba32(
            (byte)(from.R + (to.R - from.R) * amount),
            (byte)(from.G + (to.G - from.G) * amount),
            (byte)(from.B + (to.B - from.B) * amount));
    }
}
