namespace Markirator.Core.FileSystem;

/// <summary>
/// Normalizes directory paths to the format stored in the index
/// </summary>
internal static class DirectoryPath
{
    /// <summary>
    /// Full path without a trailing separator, matching the value returned by
    /// <c>Directory.GetParent(file).FullName</c> when adding directories to the index.
    /// The folder picker returns a path with a trailing slash (<c>D:\Photos\</c>); without
    /// normalization, the gallery root did not match its own directory in the database.
    /// Drive roots (<c>D:\</c>) are left unchanged
    /// </summary>
    public static string Normalize(string path)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    /// <summary>
    /// Path prefix shared by all descendant directories
    /// </summary>
    public static string ChildPrefix(string normalizedPath)
    {
        return Path.EndsInDirectorySeparator(normalizedPath)
            ? normalizedPath
            : normalizedPath + Path.DirectorySeparatorChar;
    }
}
