using LinqToDB.Mapping;

namespace Markirator.Core.GalleryManagement.Model;

/// <summary>
/// Information about a file and its attributes
/// </summary>
[Table("Files")]
public class FileInfo : IIdentifiable
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Column]
    public Guid DirectoryId { get; set; }

    /// <summary>
    /// Full path to the file
    /// </summary>
    [Column]
    public string FilePath { get; set; } = null!;

    [Column, Nullable]
    public string? ContentHash { get; set; }

    // Metadata of the bytes used to compute ContentHash; unchanged files need not be read again.
    [Column, Nullable]
    public long? HashLength { get; set; }

    [Column, Nullable]
    public long? HashLastWriteTicks { get; set; }

    public static FileInfo Build(Guid? id, Guid directoryId, string filePath)
    {
        return new FileInfo
        {
            Id = id ?? Guid.NewGuid(),
            DirectoryId = directoryId,
            FilePath = filePath,
        };
    }
}
