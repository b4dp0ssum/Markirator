namespace Markirator.Core.XnView.Settings;

internal interface IXnViewSettings
{
    string ConnectionString { get; }
    string DbFolder { get; set; }
    string DbPath { get; }
    string ImagesCatalogPath { get; set; }

    /// <summary>Directory for <c>XnView.db</c> backups.</summary>
    string BackupsFolder { get; }

    /// <summary>
    /// Number of recent backups to retain. A value of <c>0</c> or less retains all backups.
    /// </summary>
    int BackupsToKeep { get; }
}
