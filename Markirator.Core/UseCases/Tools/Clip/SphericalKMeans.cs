using Markirator.Core.Inference.Clip;

namespace Markirator.Core.UseCases.Tools.Clip;

internal static class SphericalKMeans
{
    // Cosine k-means with deterministic farthest-first seeds. No N×N distance matrix.
    // Identical directions may produce fewer than the requested number of groups.
    public static int[][] Group(IReadOnlyList<float[]> vectors, int groupCount, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(groupCount, 1);
        cancellationToken.ThrowIfCancellationRequested();
        if (vectors.Count == 0)
            return [];

        var points = vectors.Select(ClipVectors.Normalize).ToArray();
        var dimensions = points[0].Length;
        if (points.Any(x => x.Length != dimensions))
            throw new ArgumentException("All embeddings must have the same dimensions.", nameof(vectors));
        var centers = new List<float[]> { points[0] };
        var nearest = Enumerable.Repeat(2f, points.Length).ToArray();
        while (centers.Count < Math.Min(groupCount, points.Length))
        {
            var farthest = 0;
            for (var i = 0; i < points.Length; i++)
            {
                if (i % 256 == 0)
                    cancellationToken.ThrowIfCancellationRequested();
                nearest[i] = Math.Min(nearest[i], 1 - ClipVectors.Dot(points[i], centers[^1]));
                if (nearest[i] > nearest[farthest])
                    farthest = i;
            }
            if (nearest[farthest] < 1e-6f)
                break;
            centers.Add(points[farthest]);
        }

        var assignments = Enumerable.Repeat(-1, points.Length).ToArray();
        for (var iteration = 0; iteration < 50; iteration++)
        {
            var changed = false;
            var sums = centers.Select(_ => new float[dimensions]).ToArray();
            var counts = new int[centers.Count];
            for (var i = 0; i < points.Length; i++)
            {
                if (i % 64 == 0)
                    cancellationToken.ThrowIfCancellationRequested();
                var best = 0;
                var bestScore = float.NegativeInfinity;
                for (var c = 0; c < centers.Count; c++)
                {
                    var score = ClipVectors.Dot(points[i], centers[c]);
                    if (score > bestScore)
                    {
                        best = c;
                        bestScore = score;
                    }
                }
                changed |= assignments[i] != best;
                assignments[i] = best;
                counts[best]++;
                for (var d = 0; d < dimensions; d++)
                    sums[best][d] += points[i][d];
            }
            if (!changed)
                break;
            for (var c = 0; c < centers.Count; c++)
            {
                // A zero sum (opposing directions) has no defined spherical mean.
                if (counts[c] > 0 && sums[c].Any(x => x != 0))
                    centers[c] = ClipVectors.Normalize(sums[c]);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Enumerable.Range(0, points.Length)
            .GroupBy(i => assignments[i])
            .Select(g => g.OrderByDescending(i => ClipVectors.Dot(points[i], centers[g.Key])).ToArray())
            .OrderByDescending(g => g.Length)
            .ThenBy(g => g[0])
            .ToArray();
    }
}
