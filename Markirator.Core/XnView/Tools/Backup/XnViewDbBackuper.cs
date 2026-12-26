using Markirator.Core.XnView.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace Markirator.Core.XnView.Tools.Backup;

/// <summary>
/// Backs up the external <c>XnView.db</c> database before import.
/// <para>
/// Uses SQLite's backup API rather than <see cref="File.Copy(string, string)"/>:
/// XnView uses WAL mode, so a plain file copy may omit recent
/// transactions stored in <c>-wal</c>.
/// </para>
/// </summary>
internal sealed class XnViewDbBackuper : IXnViewDbBackuper
{
    private const string BackupFilePrefix = "XnView-";
    private const string BackupFileExtension = ".db";

    private readonly IXnViewSettings _settings;
    private readonly ILogger<XnViewDbBackuper> _logger;

    // CTOR
    public XnViewDbBackuper(IXnViewSettings settings, ILogger<XnViewDbBackuper> logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task<string> CreateBackup(CancellationToken cancellationToken) =>
        Task.Run(() => CreateBackupCore(cancellationToken), cancellationToken);

    private string CreateBackupCore(CancellationToken cancellationToken)
    {
        var dbPath = _settings.DbPath;

        if (!File.Exists(dbPath))
            throw new FileNotFoundException(
                $"XnView database not found: \"{dbPath}\". " +
                $"Please set the correct path to the folder containing XnView.db.",
                dbPath);

        cancellationToken.ThrowIfCancellationRequested();

        var backupsFolder = _settings.BackupsFolder;
        Directory.CreateDirectory(backupsFolder);

        var backupPath = BuildBackupPath(backupsFolder);

        try
        {
            CopyDatabase(dbPath, backupPath);
        }
        catch
        {
            // An incomplete file looks like a valid backup and would mislead the user
            // during restoration: remove it
            TryDeleteFile(backupPath);
            throw;
        }

        _logger.LogInformation("XnView database backed up: {DbPath} -> {BackupPath}", dbPath, backupPath);

        RemoveObsoleteBackups(backupsFolder, backupPath);

        return backupPath;
    }

    private static string BuildBackupPath(string backupsFolder)
    {
        // InvariantCulture: the user's calendar might use a non-Gregorian year,
        // breaking chronological sorting of backup names
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);

        var path = Path.Combine(backupsFolder, $"{BackupFilePrefix}{timestamp}{BackupFileExtension}");

        // Two backups in the same millisecond are very unlikely, but never overwrite an existing backup.
        // Use '_' for the suffix: it sorts after '.', so the suffixed backup sorts
        // after the unsuffixed one, preserving creation order (see RemoveObsoleteBackups)
        for (int i = 2; File.Exists(path); i++)
            path = Path.Combine(backupsFolder, $"{BackupFilePrefix}{timestamp}_{i:00}{BackupFileExtension}");

        return path;
    }

    private static void CopyDatabase(string dbPath, string backupPath)
    {
        // ReadWrite, not ReadOnly: reading a WAL database requires writing to the -shm index,
        // so a read-only connection would fail with "attempt to write a readonly database".
        // Pooling=false: pooling keeps the file open after Dispose, which would leave the external XnView.db
        // locked and prevent deletion of old backups
        var sourceConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false
        }.ToString();

        var backupConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = backupPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

        using var source = new SqliteConnection(sourceConnectionString);
        using var backup = new SqliteConnection(backupConnectionString);

        source.Open();
        backup.Open();

        source.BackupDatabase(backup);
    }

    private void RemoveObsoleteBackups(string backupsFolder, string createdBackupPath)
    {
        var keep = _settings.BackupsToKeep;

        if (keep <= 0)
            return;

        try
        {
            // Names contain millisecond-resolution timestamps, so sorting by name
            // matches creation order. File write times are unsuitable: file system timestamps
            // have coarser granularity, so consecutive backups may receive the same timestamp
            var obsolete = Directory
                .GetFiles(backupsFolder, $"{BackupFilePrefix}*{BackupFileExtension}")
                .OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase)
                .Skip(keep)
                .Where(x => !string.Equals(x, createdBackupPath, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            foreach (var path in obsolete)
                TryDeleteFile(path);
        }
        catch (Exception ex)
        {
            // Failure to remove old backups must not abort import: the new backup has already been created
            _logger.LogWarning(ex, "Failed to remove obsolete XnView backups from {BackupsFolder}", backupsFolder);
        }
    }

    private void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete file {Path}", path);
        }
    }
}
