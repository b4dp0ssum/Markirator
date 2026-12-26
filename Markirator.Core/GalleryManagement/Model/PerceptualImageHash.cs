using LinqToDB.Mapping;
using System.Globalization;

namespace Markirator.Core.GalleryManagement.Model;

[Table("PerceptualImageHashes")]
internal sealed class PerceptualImageHash : IIdentifiable
{
    [PrimaryKey] public Guid Id { get; set; }
    [Column] public string AlgorithmKey { get; set; } = string.Empty;
    [Column] public long Length { get; set; }
    [Column] public long LastWriteTicks { get; set; }
    // Hex avoids SQLite's signed 64-bit integer limit.
    [Column] public string HashHex { get; set; } = string.Empty;

    public ulong? TryRead(string algorithmKey, long length, long lastWriteTicks) =>
        AlgorithmKey == algorithmKey && Length == length && LastWriteTicks == lastWriteTicks
        && HashHex.Length == 16 && ulong.TryParse(HashHex, NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture, out var hash) ? hash : null;

    public static PerceptualImageHash Build(Guid fileId, string algorithmKey, long length, long lastWriteTicks, ulong hash) =>
        new()
        {
            Id = fileId,
            AlgorithmKey = algorithmKey,
            Length = length,
            LastWriteTicks = lastWriteTicks,
            HashHex = hash.ToString("X16", CultureInfo.InvariantCulture)
        };
}
