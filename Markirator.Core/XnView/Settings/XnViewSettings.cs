using Microsoft.Extensions.Configuration;

namespace Markirator.Core.XnView.Settings;

internal class XnViewSettings : IXnViewSettings
{
    private const int DefaultBackupsToKeep = 5;

    private readonly IConfigurationRoot _config;
    private string? _dbFolderOverride;
    private string? _imagesCatalogPathOverride;

    private static string DbName => "XnView.db";

    public virtual string DbFolder
    {
        get => _dbFolderOverride ?? _config.GetSection(nameof(XnViewSettings))[nameof(DbFolder)]!;
        set => _dbFolderOverride = value;
    }

    public string DbPath => Path.Combine(DbFolder, DbName);

    public string ConnectionString => $"Data Source={DbPath};";

    public string ImagesCatalogPath
    {
        get => _imagesCatalogPathOverride ?? _config.GetSection(nameof(XnViewSettings))[nameof(ImagesCatalogPath)]!;
        set => _imagesCatalogPathOverride = value;
    }

    public string BackupsFolder
    {
        get
        {
            var configured = _config.GetSection(nameof(XnViewSettings))[nameof(BackupsFolder)];
            return string.IsNullOrWhiteSpace(configured) ? AppPaths.XnViewBackupsDirectory : configured;
        }
    }

    public int BackupsToKeep
    {
        get
        {
            var configured = _config.GetSection(nameof(XnViewSettings))[nameof(BackupsToKeep)];
            return int.TryParse(configured, out var value) ? value : DefaultBackupsToKeep;
        }
    }

    // CTOR
    public XnViewSettings(IConfigurationRoot config)
    {
        _config = config;
    }
}
