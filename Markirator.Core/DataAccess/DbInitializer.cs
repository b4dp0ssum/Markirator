using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.GalleryManagement.Model;
using Microsoft.Extensions.Logging;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.DataAccess;

internal class DbInitializer(DataOptions dataOptions, ILogger<DbInitializer> logger) : IDbInitializer
{
    public void Initialize()
    {
        logger.LogInformation("Database schema initialization started");

        using var db = new DataConnection(dataOptions);

        // Create tables if they do not exist
        db.CreateTable<Gallery>(tableOptions: TableOptions.CheckExistence);
        db.CreateTable<DirectoryInfo>(tableOptions: TableOptions.CheckExistence);
        db.CreateTable<FileInfo>(tableOptions: TableOptions.CheckExistence);
        db.CreateTable<FileAttribute>(tableOptions: TableOptions.CheckExistence);
        db.CreateTable<ClipEmbedding>(tableOptions: TableOptions.CheckExistence);
        db.CreateTable<PerceptualImageHash>(tableOptions: TableOptions.CheckExistence);
        db.CreateTable<ImageSet>(tableOptions: TableOptions.CheckExistence);
        db.CreateTable<ImageSetFile>(tableOptions: TableOptions.CheckExistence);
        db.Execute("CREATE INDEX IF NOT EXISTS IX_ImageSets_GalleryId_ParentId ON ImageSets (GalleryId, ParentId)");
        db.Execute("CREATE UNIQUE INDEX IF NOT EXISTS IX_ImageSetFiles_SetId_FileInfoId ON ImageSetFiles (SetId, FileInfoId)");
        db.Execute("CREATE INDEX IF NOT EXISTS IX_ImageSetFiles_FileInfoId ON ImageSetFiles (FileInfoId)");
        // Upgrade existing portable databases without rebuilding Files or losing attributes.
        var columns = db.Query<string>("SELECT name FROM pragma_table_info('Files')")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!columns.Contains("ContentHash"))
            db.Execute("ALTER TABLE Files ADD COLUMN ContentHash TEXT NULL");
        if (!columns.Contains("HashLength"))
            db.Execute("ALTER TABLE Files ADD COLUMN HashLength INTEGER NULL");
        if (!columns.Contains("HashLastWriteTicks"))
            db.Execute("ALTER TABLE Files ADD COLUMN HashLastWriteTicks INTEGER NULL");
        db.Execute("CREATE INDEX IF NOT EXISTS IX_Files_ContentHash ON Files (ContentHash)");

        // IF NOT EXISTS also adds indexes to existing databases; repeated execution is safe.
        db.Execute("CREATE INDEX IF NOT EXISTS IX_Directories_GalleryId_Path ON Directories (GalleryId, Path)");
        db.Execute("CREATE INDEX IF NOT EXISTS IX_Files_DirectoryId ON Files (DirectoryId)");
        db.Execute("CREATE INDEX IF NOT EXISTS IX_Files_FilePath ON Files (FilePath)");
        db.Execute("CREATE INDEX IF NOT EXISTS IX_FileAttributes_FileInfoId_Name ON FileAttributes (FileInfoId, Name)");
        // The tag filter uses lower(Value), so an expression index is required.
        db.Execute("CREATE INDEX IF NOT EXISTS IX_FileAttributes_LowerValue ON FileAttributes (lower(Value))");

        logger.LogInformation("Database schema initialization completed");
    }
}
