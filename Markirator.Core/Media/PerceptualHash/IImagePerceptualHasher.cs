namespace Markirator.Core.Media.PerceptualHash;

internal interface IImagePerceptualHasher
{
    string AlgorithmKey { get; }
    Task<ulong> Compute(string filePath, CancellationToken cancellationToken);
}
