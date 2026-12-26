using LinqToDB.Mapping;
using System.Buffers.Binary;

namespace Markirator.Core.GalleryManagement.Model;

[Table("ClipEmbeddings")]
internal sealed class ClipEmbedding : IIdentifiable
{
    // The file ID is also the cache key: at most one model's embedding per file.
    [PrimaryKey] public Guid Id { get; set; }
    [Column] public string ModelKey { get; set; } = string.Empty;
    [Column] public long Length { get; set; }
    [Column] public long LastWriteTicks { get; set; }
    [Column] public byte[] Vector { get; set; } = [];

    public float[]? TryRead(string modelKey, long length, long lastWriteTicks)
    {
        if (ModelKey != modelKey || Length != length || LastWriteTicks != lastWriteTicks ||
            Vector.Length != 512 * sizeof(float))
            return null;

        var result = new float[512];
        for (var i = 0; i < result.Length; i++)
            result[i] = BinaryPrimitives.ReadSingleLittleEndian(Vector.AsSpan(i * sizeof(float)));
        try
        {
            return Inference.Clip.ClipVectors.Normalize(result);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    public static ClipEmbedding Build(Guid fileId, string modelKey, long length, long lastWriteTicks, float[] vector)
    {
        if (vector.Length != 512)
            throw new ArgumentException("Expected 512 CLIP dimensions.", nameof(vector));
        var bytes = new byte[vector.Length * sizeof(float)];
        for (var i = 0; i < vector.Length; i++)
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * sizeof(float)), vector[i]);
        return new ClipEmbedding
        {
            Id = fileId,
            ModelKey = modelKey,
            Length = length,
            LastWriteTicks = lastWriteTicks,
            Vector = bytes
        };
    }
}
