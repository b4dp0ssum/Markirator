using LinqToDB.Mapping;

namespace Markirator.Core.GalleryManagement.Model;

/// <summary>
/// Information about a directory (folder) and its contents
/// </summary>
[Table("Directories")]
public class DirectoryInfo : IIdentifiable
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Column]
    public Guid GalleryId { get; set; }

    /// <summary>
    /// Full path to the directory (folder) in the file system
    /// </summary>
    [Column]
    public string Path { get; set; } = null!;

    public static DirectoryInfo BuildNew(Guid galleryId, string path)
    {
        return new DirectoryInfo
        {
            Id = Guid.NewGuid(),
            GalleryId = galleryId,
            Path = path,
        };
    }
}
