using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.DataAccess.Galleries;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Markirator.Core.DataAccess;

internal static class DependencyInjectionExtensions
{
    /// <summary>
    /// SQL command timeout in seconds. Long enough for batch inserts of 500 rows,
    /// while preventing stalled queries (for example, on a locked database) from hanging indefinitely.
    /// </summary>
    private const int CommandTimeoutSeconds = 30;

    public static void AddDataAccess(this IServiceCollection services)
    {
        // Absolute path based on the executable directory: a relative path would depend on the current working directory.
        AddDataAccessCore(services, BuildDataOptions(AppPaths.DatabasePath));
    }

    /// <summary>
    /// Registers DataAccess with an explicit database path (for tests).
    /// </summary>
    public static void AddDataAccessWithDbPath(this IServiceCollection services, string dbPath)
    {
        AddDataAccessCore(services, BuildDataOptions(dbPath));
    }

    private static void AddDataAccessCore(IServiceCollection services, DataOptions dataOptions)
    {
        services.AddSingleton(dataOptions);
        services.AddSingleton<IDbInitializer, DbInitializer>();
        services.AddScoped(x =>
        {
            var db = new DataConnection(x.GetRequiredService<DataOptions>());
            db.CommandTimeout = CommandTimeoutSeconds;
            (db as IDataContext).CloseAfterUse = false;
            return db;
        });
        services.AddScoped<IFileAttributesRepository, FileAttributesRepository>();
        services.AddScoped<IGalleriesRepository, GalleriesRepository>();
        services.AddScoped<IDirectoriesRepository, DirectoriesRepository>();
        services.AddScoped<IFilesRepository, FilesRepository>();
        services.AddScoped<Sets.ISetsRepository, Sets.SetsRepository>();
        services.AddScoped<ClipEmbeddings.IClipEmbeddingsRepository, ClipEmbeddings.ClipEmbeddingsRepository>();
        services.AddScoped<PerceptualHashes.IPerceptualHashesRepository, PerceptualHashes.PerceptualHashesRepository>();
    }

    private static DataOptions BuildDataOptions(string dbPath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            ForeignKeys = true
        }.ToString();

        return new DataOptions()
            .UseSQLite()
            .UseConnectionString(connectionString);
    }
}
