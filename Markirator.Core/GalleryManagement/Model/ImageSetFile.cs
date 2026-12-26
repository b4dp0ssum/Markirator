using LinqToDB.Mapping;

namespace Markirator.Core.GalleryManagement.Model;

[Table("ImageSetFiles")]
public sealed class ImageSetFile : IIdentifiable
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Column]
    public Guid SetId { get; set; }

    [Column]
    public Guid FileInfoId { get; set; }
}
