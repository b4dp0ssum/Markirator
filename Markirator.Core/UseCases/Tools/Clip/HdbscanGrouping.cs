using HdbscanSharp.Distance;
using HdbscanSharp.Runner;
using Markirator.Core.Inference.Clip;

namespace Markirator.Core.UseCases.Tools.Clip;

internal sealed record ClipClustering(int[][] Groups, int[] Ungrouped);

internal static class HdbscanGrouping
{
    // Keep duplicate embeddings finite when HDBSCAN computes stability as 1 / distance.
    private const double MinimumDistance = 1e-7;

    public static ClipClustering Group(
        IReadOnlyList<float[]> vectors, int minimumGroupSize, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumGroupSize, 2);
        cancellationToken.ThrowIfCancellationRequested();
        if (vectors.Count == 0)
            return new([], []);

        var points = new float[vectors.Count][];
        for (var i = 0; i < points.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            points[i] = ClipVectors.Normalize(vectors[i]);
            if (points[i].Length != points[0].Length)
                throw new ArgumentException("All embeddings must have the same dimensions.", nameof(vectors));
        }
        if (points.Length < minimumGroupSize)
            return new([], [.. Enumerable.Range(0, points.Length)]);

        // Compute distances on demand, not in an N×N distance cache.
        // The library includes the point itself in MinPoints.
        var cosineDistance = GenericCosineSimilarity.GetFunc(points);
        double Distance(int left, int right)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return left == right ? 0 : Math.Clamp(cosineDistance(left, right), MinimumDistance, 2);
        }

        // HDBSCAN excludes its root cluster. Handle the degenerate all-identical case explicitly,
        // instead of reporting a collection of duplicates as noise or giving it infinite stability.
        if (Enumerable.Range(1, points.Length - 1).All(i => Distance(0, i) <= MinimumDistance))
            return new([[.. Enumerable.Range(0, points.Length)]], []);

        var result = HdbscanRunner.Run(points.Length, Math.Min(5, minimumGroupSize), minimumGroupSize, Distance);
        cancellationToken.ThrowIfCancellationRequested();

        // Label 0 is noise in HdbscanSharp (not -1 as in some other implementations).
        var groups = Enumerable.Range(0, points.Length)
            .Where(i => result.Labels[i] > 0)
            .GroupBy(i => result.Labels[i])
            .Select(g => OrderByCentrality(g.ToArray(), points, cancellationToken))
            .OrderByDescending(g => g.Length)
            .ThenBy(g => g.Min())
            .ToArray();
        var ungrouped = Enumerable.Range(0, points.Length).Where(i => result.Labels[i] == 0).ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        return new(groups, ungrouped);
    }

    private static int[] OrderByCentrality(int[] indices, float[][] points, CancellationToken cancellationToken)
    {
        var sum = new float[points[0].Length];
        foreach (var index in indices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var d = 0; d < sum.Length; d++)
                sum[d] += points[index][d];
        }
        if (sum.All(x => x == 0))
            return indices;
        var center = ClipVectors.Normalize(sum);
        return [.. indices.OrderByDescending(i => ClipVectors.Dot(points[i], center)).ThenBy(i => i)];
    }
}
