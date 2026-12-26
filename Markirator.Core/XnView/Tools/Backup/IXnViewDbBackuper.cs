namespace Markirator.Core.XnView.Tools.Backup;

internal interface IXnViewDbBackuper
{
    /// <summary>
    /// Backs up <c>XnView.db</c> and returns the backup path.
    /// </summary>
    Task<string> CreateBackup(CancellationToken cancellationToken);
}
