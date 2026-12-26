namespace Markirator.Core.Inference.Clip;

internal interface IClipImageEncoder
{
    string ModelKey { get; }
    Task Load(string modelPath, CancellationToken cancellationToken);
    Task<float[]> Encode(string imagePath, CancellationToken cancellationToken);
}
