using Markirator.Core.Reports;
using Markirator.Core.XnView.DataAccess.Repositories.Interfaces;
using Markirator.Core.XnView.Settings;
using Microsoft.Data.Sqlite;

namespace Markirator.Core.XnView.DataAccess.Repositories;

internal sealed class XnViewAttributesReader(IXnViewSettings settings) : IXnViewAttributesReader
{
    // Microsoft.Data.Sqlite performs I/O synchronously, even through its async API.
    public Task<XnViewAttributesSnapshot> Read(
        IReadOnlyCollection<string> filePaths,
        CancellationToken cancellationToken)
    {
        return Task.Run(() => ReadCore(filePaths, cancellationToken), cancellationToken);
    }

    private XnViewAttributesSnapshot ReadCore(
        IReadOnlyCollection<string> filePaths,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(settings.DbPath))
            throw new FileNotFoundException($"XnView database not found: \"{settings.DbPath}\".", settings.DbPath);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = settings.DbPath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(deferred: true);

        var records = new List<ReportRecord>();
        var targets = filePaths
            .Select(Path.GetFullPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var directories = targets
            .Select(Path.GetDirectoryName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var folders = new Dictionary<long, string>();

        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = "SELECT FolderID, Pathname FROM Folders";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();

                var folder = reader.GetString(1);
                try
                {
                    var normalized = folder.Replace('/', Path.DirectorySeparatorChar);
                    if (normalized.StartsWith('@'))
                    {
                        if (string.IsNullOrWhiteSpace(settings.ImagesCatalogPath))
                            throw new ArgumentException("Images Catalog is required for relative XnView folders.");

                        normalized = Path.Combine(
                            settings.ImagesCatalogPath,
                            normalized[1..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    }

                    normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(normalized));
                    if (directories.Contains(normalized))
                        folders.Add(reader.GetInt64(0), normalized);
                }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    records.Add(new ReportRecord(ReportLevel.Warning, $"Skipped XnView folder \"{folder}\": {ex.Message}"));
                }
            }
        }

        var tags = new Dictionary<long, (string Label, long Parent)>();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = "SELECT TagID, Label, ParentID FROM Tags";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                tags.Add(reader.GetInt64(0), (
                    reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    reader.IsDBNull(2) ? -1 : reader.GetInt64(2)));
            }
        }

        var images = new Dictionary<long, (string Path, int? Rating)>();
        foreach (var batch in folders.Keys.Chunk(200))
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            var parameters = AddIds(command, batch);
            command.CommandText = $"""
                SELECT ImageID, FolderID, Filename,
                    CASE WHEN typeof(Rating) = 'integer' AND Rating BETWEEN 0 AND 5 THEN Rating END
                FROM Images WHERE FolderID IN ({parameters})
                """;
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = reader.GetString(2);
                // Only filenames are valid here; malformed external rows must not escape their folder.
                if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(['/', '\\']) >= 0 || Path.IsPathRooted(name))
                    continue;

                var path = Path.GetFullPath(Path.Combine(folders[reader.GetInt64(1)], name));
                if (!targets.Contains(path))
                    continue;

                int? rating = null;
                if (!reader.IsDBNull(3) && reader.GetInt64(3) is >= 0 and <= 5)
                    rating = (int)reader.GetInt64(3);
                else
                    records.Add(new ReportRecord(ReportLevel.Warning, $"Invalid XnView rating for \"{path}\"; UserRate was preserved."));

                images.Add(reader.GetInt64(0), (path, rating));
            }
        }

        var categories = images.Keys.ToDictionary(id => id, _ => new HashSet<string>(StringComparer.Ordinal));
        var invalidCategories = new HashSet<long>();
        var categoryPaths = new Dictionary<long, string?>();
        foreach (var batch in images.Keys.Chunk(200))
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            var parameters = AddIds(command, batch);
            command.CommandText = $"SELECT ImageID, TagID FROM TagsTree WHERE ImageID IN ({parameters})";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var imageId = reader.GetInt64(0);
                var tagId = reader.GetInt64(1);
                if (!categoryPaths.TryGetValue(tagId, out var category))
                {
                    category = BuildCategoryPath(tagId, tags, cancellationToken);
                    categoryPaths.Add(tagId, category);
                }

                if (category is null)
                    invalidCategories.Add(imageId);
                else
                    categories[imageId].Add(category);
            }
        }

        foreach (var id in invalidCategories)
            records.Add(new ReportRecord(ReportLevel.Warning,
                $"Invalid XnView category hierarchy for \"{images[id].Path}\"; XnView_Tag attributes were preserved."));

        var result = images
            .Select(pair => new XnViewImageAttributes(
                pair.Value.Path,
                invalidCategories.Contains(pair.Key) ? null : categories[pair.Key].Order(StringComparer.Ordinal).ToArray(),
                pair.Value.Rating))
            .ToArray();

        return new XnViewAttributesSnapshot(result, records);
    }

    private static string AddIds(SqliteCommand command, IEnumerable<long> ids)
    {
        var names = ids.Select((id, index) =>
        {
            var name = $"$id{index}";
            command.Parameters.AddWithValue(name, id);
            return name;
        });

        return string.Join(", ", names);
    }

    private static string? BuildCategoryPath(
        long id,
        IReadOnlyDictionary<long, (string Label, long Parent)> tags,
        CancellationToken cancellationToken)
    {
        var labels = new Stack<string>();
        var visited = new HashSet<long>();
        while (tags.TryGetValue(id, out var tag))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!visited.Add(id) || string.IsNullOrWhiteSpace(tag.Label))
                return null;

            // Escape literal separators, so a category named "Animals/Cats" cannot
            // collide with a Cats category beneath Animals.
            labels.Push(tag.Label.Replace("\\", "\\\\").Replace("/", "\\/"));
            id = tag.Parent;
            if (id <= 0)
                return string.Join("/", labels);
        }

        return null;
    }
}
