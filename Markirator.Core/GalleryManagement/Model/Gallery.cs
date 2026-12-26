using LinqToDB.Mapping;

namespace Markirator.Core.GalleryManagement.Model;

/// <summary>
/// Information about a user gallery.
/// Stores a reference to the gallery directory and
/// settings specific to the current gallery
/// </summary>
[Table("Galleries")]
public class Gallery : IIdentifiable
{
    /// <summary>
    /// Unique gallery identifier in the database
    /// </summary>
    [PrimaryKey]
    public Guid Id { get; set; }

    [Column]
    public string? Name { get; set; }

    /// <summary>
    /// Regular expression for filtering files
    /// (files that do not match are excluded from
    /// the gallery view and processing)
    /// </summary>
    [Column, Nullable]
    public string? Regex { get; set; }

    /// <summary>
    /// Gallery root: information about the file system directory
    /// containing the user's gallery files
    /// </summary>
    [Column]
    public string RootPath { get; set; } = null!;

    public static Gallery Build(
        Guid? id,
        string? name,
        string? regex,
        string rootPath)
    {
        return new Gallery
        {
            Id = id ?? Guid.NewGuid(),
            Name = name,
            Regex = regex,
            RootPath = rootPath,
        };
    }
}
