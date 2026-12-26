using System.Numerics;

namespace Markirator.Core.UseCases.Tools.ImageGrouping;

internal sealed record PerceptualHashCluster(int[] Indices, int MaximumDistance);

internal static class PerceptualHashGrouping
{
    public static int Distance(ulong left, ulong right) => BitOperations.PopCount(left ^ right);

    // Deterministic greedy complete-link grouping: EVERY pair must satisfy the threshold.
    // Connected components would incorrectly join A and C merely because both resemble B.
    public static PerceptualHashCluster[] Group(
        IReadOnlyList<ulong> hashes, int threshold, CancellationToken cancellationToken)
    {
        if (threshold is < 0 or > 64)
            throw new ArgumentOutOfRangeException(nameof(threshold));
        cancellationToken.ThrowIfCancellationRequested();
        var groups = new List<WorkingGroup>();
        var known = new Dictionary<ulong, int>();
        HashTree? tree = null;
        for (var i = 0; i < hashes.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var hash = hashes[i];
            if (known.TryGetValue(hash, out var existing))
            {
                groups[existing].Indices.Add(i);
                continue;
            }
            var selected = -1;
            foreach (var candidate in (tree?.Find(hash, threshold, cancellationToken) ?? [])
                         .OrderBy(x => x.Distance).ThenBy(x => x.Group))
            {
                var group = groups[candidate.Group];
                var maximum = group.MaximumDistance;
                var fits = true;
                foreach (var member in group.Hashes)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var distance = Distance(hash, member);
                    if (distance > threshold)
                    {
                        fits = false;
                        break;
                    }
                    maximum = Math.Max(maximum, distance);
                }
                if (!fits)
                    continue;
                selected = candidate.Group;
                group.MaximumDistance = maximum;
                break;
            }
            if (selected < 0)
            {
                selected = groups.Count;
                groups.Add(new WorkingGroup());
                if (tree is null)
                    tree = new HashTree(hash, selected);
                else
                    tree.Add(hash, selected, cancellationToken);
            }
            groups[selected].Indices.Add(i);
            groups[selected].Hashes.Add(hash);
            known.Add(hash, selected);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return [.. groups.Select(g => new PerceptualHashCluster([.. g.Indices], g.MaximumDistance))
            .OrderByDescending(g => g.Indices.Length).ThenBy(g => g.Indices[0])];
    }

    private sealed class WorkingGroup
    {
        public List<int> Indices { get; } = [];
        public List<ulong> Hashes { get; } = [];
        public int MaximumDistance { get; set; }
    }

    // BK-tree over group representatives. No N×N distance matrix; identical hashes are bucketed.
    private sealed class HashTree(ulong hash, int group)
    {
        private readonly Dictionary<int, HashTree> _children = [];

        public void Add(ulong value, int index, CancellationToken cancellationToken)
        {
            var node = this;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var distance = Distance(value, node.Hash);
                if (node._children.TryGetValue(distance, out var child))
                    node = child;
                else
                {
                    node._children.Add(distance, new HashTree(value, index));
                    return;
                }
            }
        }

        private ulong Hash { get; } = hash;
        private int Group { get; } = group;

        public List<(int Group, int Distance)> Find(ulong value, int threshold, CancellationToken cancellationToken)
        {
            var result = new List<(int, int)>();
            var pending = new Stack<HashTree>();
            pending.Push(this);
            while (pending.TryPop(out var node))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var distance = Distance(value, node.Hash);
                if (distance <= threshold)
                    result.Add((node.Group, distance));
                foreach (var (edge, child) in node._children)
                    if (edge >= distance - threshold && edge <= distance + threshold)
                        pending.Push(child);
            }
            return result;
        }
    }
}
