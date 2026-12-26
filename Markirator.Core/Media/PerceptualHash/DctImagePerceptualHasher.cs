using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Markirator.Core.Media.PerceptualHash;

internal sealed class DctImagePerceptualHasher : IImagePerceptualHasher
{
    private const int Size = 32;
    private const int Frequencies = 8;
    private static readonly double[,] Cosines = BuildCosines();

    // Changing preprocessing or coefficient selection must invalidate persisted hashes.
    public string AlgorithmKey => "phash-dct32-low8-median-rgb-white-auto-orient-v1";

    public async Task<ulong> Compute(string filePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var image = await Image.LoadAsync<Rgba32>(new DecoderOptions { MaxFrames = 1 }, filePath, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        image.Mutate(x => x.AutoOrient().Resize(new ResizeOptions
        {
            Size = new Size(Size, Size),
            Mode = ResizeMode.Stretch,
            Sampler = KnownResamplers.Bicubic
        }));

        // Use the first frame; composite transparency onto white consistently across formats.
        var pixels = new double[Size, Size];
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                var pixel = image[x, y];
                var alpha = pixel.A / 255d;
                pixels[y, x] = (0.299 * pixel.R + 0.587 * pixel.G + 0.114 * pixel.B) * alpha + 255 * (1 - alpha);
            }

        // Separable orthonormal DCT-II: only the lowest 8×8 frequencies are needed.
        var horizontal = new double[Size, Frequencies];
        for (var y = 0; y < Size; y++)
            for (var u = 0; u < Frequencies; u++)
                for (var x = 0; x < Size; x++)
                    horizontal[y, u] += pixels[y, x] * Cosines[u, x];

        var coefficients = new double[Frequencies * Frequencies];
        for (var v = 0; v < Frequencies; v++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var u = 0; u < Frequencies; u++)
            {
                double value = 0;
                for (var y = 0; y < Size; y++)
                    value += horizontal[y, u] * Cosines[v, y];
                // Suppress round-off around zero (especially for flat images).
                coefficients[v * Frequencies + u] = Math.Abs(value) < 1e-8 ? 0 : value;
            }
        }
        var ordered = coefficients.Order().ToArray();
        var median = (ordered[31] + ordered[32]) / 2;
        ulong hash = 0;
        for (var i = 0; i < coefficients.Length; i++)
            if (coefficients[i] > median)
                hash |= 1UL << i;
        cancellationToken.ThrowIfCancellationRequested();
        return hash;
    }

    private static double[,] BuildCosines()
    {
        var result = new double[Frequencies, Size];
        for (var frequency = 0; frequency < Frequencies; frequency++)
            for (var x = 0; x < Size; x++)
                result[frequency, x] = Math.Cos((2 * x + 1) * frequency * Math.PI / (2 * Size))
                    * Math.Sqrt((frequency == 0 ? 1d : 2d) / Size);
        return result;
    }
}
