using LinqToDB.Mapping;

namespace Markirator.Core.GalleryManagement.Model;

[Table("ImageSets")]
public sealed class ImageSet : IIdentifiable
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Column]
    public Guid GalleryId { get; set; }

    [Column, Nullable]
    public Guid? ParentId { get; set; }

    [Column]
    public string Name { get; set; } = string.Empty;
}
