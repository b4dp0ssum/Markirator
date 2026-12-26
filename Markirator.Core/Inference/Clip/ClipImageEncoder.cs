using Microsoft.ML.OnnxRuntime;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;
using System.Security.Cryptography;

namespace Markirator.Core.Inference.Clip;

internal sealed class ClipImageEncoder : IClipImageEncoder, IDisposable
{
    private InferenceSession? _session;
    public string ModelKey { get; private set; } = string.Empty;

    public async Task Load(string modelPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(modelPath))
            throw new FileNotFoundException(
                "CLIP vision_model.onnx was not found. Run the CLIP step in Install-Models.ps1 or select the installed model.",
                modelPath);

        await using var stream = File.OpenRead(modelPath);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        var session = await Task.Run(() =>
        {
            using var options = new SessionOptions();
            return new InferenceSession(modelPath, options);
        }, cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (session.InputMetadata.Count != 1 ||
                !session.InputMetadata.TryGetValue("pixel_values", out var input) ||
                input.ElementType != typeof(float) ||
                input.Dimensions.Length != 4 ||
                // The supported Xenova export declares all four input axes dynamic.
                input.Dimensions[1] is not (3 or -1) ||
                input.Dimensions[2] is not (224 or -1) || input.Dimensions[3] is not (224 or -1) ||
                input.Dimensions[0] is not (1 or -1) ||
                !session.OutputMetadata.TryGetValue("image_embeds", out var output) ||
                output.ElementType != typeof(float) ||
                output.Dimensions.Length != 2 || output.Dimensions[1] != 512)
                throw new InvalidOperationException(
                    "Expected the CLIP ViT-B/32 vision encoder (pixel_values → image_embeds, 224px, 512 dimensions). " +
                    "Use Xenova/clip-vit-base-patch32/onnx/vision_model.onnx, not the combined or text model. " +
                    "Inputs: " + string.Join("; ", session.InputMetadata.Select(x => $"{x.Key}[{string.Join(",", x.Value.Dimensions)}]")) +
                    ". Outputs: " + string.Join("; ", session.OutputMetadata.Select(x => $"{x.Key}[{string.Join(",", x.Value.Dimensions)}]")));

            _session?.Dispose();
            _session = session;
            ModelKey = $"{ClipImagePreprocessor.Version}:{Convert.ToHexString(hash)}";
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    public Task<float[]> Encode(string imagePath, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var session = _session ?? throw new InvalidOperationException("CLIP is not loaded.");
            cancellationToken.ThrowIfCancellationRequested();
            using var image = Image.Load<Rgb24>(new DecoderOptions { MaxFrames = 1 }, imagePath);
            var tensor = ClipImagePreprocessor.Prepare(image);
            cancellationToken.ThrowIfCancellationRequested();
            using var options = new RunOptions();
            using var registration = cancellationToken.Register(() => options.Terminate = true);
            try
            {
                using var results = session.Run(
                    [NamedOnnxValue.CreateFromTensor("pixel_values", tensor)], ["image_embeds"], options);
                cancellationToken.ThrowIfCancellationRequested();
                var vector = results.Single().AsTensor<float>().ToArray();
                if (vector.Length != 512)
                    throw new InvalidOperationException("CLIP returned an unexpected embedding size.");
                return ClipVectors.Normalize(vector);
            }
            catch (OnnxRuntimeException) when (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }
        }, cancellationToken);

    public void Dispose() => _session?.Dispose();
}
