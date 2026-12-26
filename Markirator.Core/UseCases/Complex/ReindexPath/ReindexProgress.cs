namespace Markirator.Core.UseCases.Complex.ReindexPath;

/// <summary>
/// Path indexing stage
/// </summary>
public enum ReindexStage
{
    /// <summary>
    /// File system traversal; the total file count is not yet known
    /// </summary>
    Scanning,

    /// <summary>
    /// Writing new files to the database
    /// </summary>
    Indexing,

    /// <summary>
    /// Removing missing files and directories from the database
    /// </summary>
    Cleanup
}

/// <summary>
/// Indexing progress: current stage and number of processed files
/// </summary>
public record ReindexProgress(ReindexStage Stage, int Processed = 0, int Total = 0)
{
    /// <summary>
    /// Progress as a percentage; 0 until the total file count is known
    /// </summary>
    public float Percent => Total <= 0 ? 0f : (float)Processed / Total * 100f;
}
