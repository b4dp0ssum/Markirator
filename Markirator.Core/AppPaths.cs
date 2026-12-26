namespace Markirator.Core;

/// <summary>
/// Application file paths.
/// <para>
/// The application is portable: settings, the database, logs, Qdrant data, and XnView backups reside
/// next to the executable. Install it in a writable location, not in <c>Program Files</c>.
/// </para>
/// </summary>
public static class AppPaths
{
    public const string ApplicationName = "Markirator";
    public const string SettingsFileName = "appsettings.json";

    /// <summary>Application directory (containing the executable), also used for all data.</summary>
    public static string DataDirectory { get; } = AppContext.BaseDirectory;

    /// <summary>SQLite database file.</summary>
    public static string DatabasePath => Path.Combine(DataDirectory, "markirator.db");

    /// <summary>The single settings file, read by the application and written by the settings dialog.</summary>
    public static string SettingsPath => Path.Combine(DataDirectory, SettingsFileName);

    /// <summary>
    /// Local Qdrant server data directory (storage/snapshots), also where
    /// Install-Models.ps1 installs <c>qdrant.exe</c>.
    /// </summary>
    public static string QdrantDataDirectory => Path.Combine(DataDirectory, "qdrant");

    /// <summary>
    /// Default backup directory for the external XnView database; overridden by the setting
    /// <c>XnViewSettings:BackupsFolder</c>.
    /// </summary>
    public static string XnViewBackupsDirectory => Path.Combine(DataDirectory, "XnViewBackups");

    /// <summary>
    /// Resolves a configured path to an absolute path relative to the application directory.
    /// <para>
    /// Both relative (<c>models\x.onnx</c>) and drive-relative (<c>\models\x.onnx</c>) paths
    /// are treated as relative to the executable directory. For the latter,
    /// <see cref="Path.IsPathRooted(string)"/> returns <c>true</c> despite the missing drive:
    /// such a path would resolve to the process's current drive root rather than the application directory.
    /// Use <see cref="Path.IsPathFullyQualified(string)"/> instead; it recognizes UNC paths
    /// as fully qualified.
    /// </para>
    /// </summary>
    public static string ResolveAppRelative(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathFullyQualified(path))
            return path;

        // Remove leading separators; otherwise, GetFullPath would use only the drive root from the base path.
        var relative = path.TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return Path.GetFullPath(relative, AppContext.BaseDirectory);
    }
}
