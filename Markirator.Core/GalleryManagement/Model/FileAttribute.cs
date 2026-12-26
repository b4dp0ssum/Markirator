using LinqToDB.Mapping;

namespace Markirator.Core.GalleryManagement.Model;

[Table("FileAttributes")]
public class FileAttribute : IIdentifiable
{
    /// <summary>
    /// Unique attribute identifier
    /// </summary>
    [PrimaryKey]
    public Guid Id { get; set; }

    [Column]
    public Guid FileInfoId { get; set; }

    /// <summary>
    /// Attribute category or source. This field can contain any value
    /// and is used only to group attributes
    /// by a common characteristic.
    /// </summary>
    [Column, Nullable]
    public string? Name { get; set; }

    /// <summary>
    /// Attribute value. In abstract terms, this is the file's tag.
    /// </summary>
    [Column, Nullable]
    public string? Value { get; set; }

    /// <summary>
    /// Attribute creation (or update) date and time
    /// </summary>
    [Column]
    public DateTime Timestamp { get; set; }

    public static FileAttribute Build(
        Guid? id,
        Guid fileInfoId,
        string name,
        string value)
    {
        return new FileAttribute
        {
            Id = id ?? Guid.NewGuid(),
            FileInfoId = fileInfoId,
            Name = name,
            Value = value,
            Timestamp = DateTime.Now,
        };
    }
}
