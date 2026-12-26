using Markirator.Core.DataAccess.Files;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Tools.FileHashing;

internal class FileHashUpdater(IFilesRepository repository, ILogger<FileHashUpdater> logger) : IFileHashUpdater
{
    public async Task<IReadOnlySet<Guid>> Update(IEnumerable<FileInfo> files, CancellationToken cancellationToken)
    {
        var available = new HashSet<Guid>();
        foreach (var chunk in files.Chunk(300))
        {
            var changed = new List<FileInfo>();
            foreach (var file in chunk)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var disk = new System.IO.FileInfo(file.FilePath);
                    if (disk.Exists && (string.IsNullOrEmpty(file.ContentHash) ||
                        file.HashLength != disk.Length || file.HashLastWriteTicks != disk.LastWriteTimeUtc.Ticks))
                    {
                        var length = disk.Length;
                        var lastWrite = disk.LastWriteTimeUtc.Ticks;
                        await using var stream = new FileStream(file.FilePath, FileMode.Open, FileAccess.Read,
                            FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
                        disk.Refresh();
                        if (!disk.Exists || disk.Length != length || disk.LastWriteTimeUtc.Ticks != lastWrite)
                            throw new IOException("File changed while hashing.");
                        file.ContentHash = hash;
                        file.HashLength = length;
                        file.HashLastWriteTicks = lastWrite;
                        changed.Add(file);
                    }
                    // Soft reindex keeps missing files as Restore sources, using their saved hash.
                    if (!string.IsNullOrEmpty(file.ContentHash))
                        available.Add(file.Id);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning(ex, "Cannot fingerprint {FilePath} for Restore", file.FilePath);
                }
            }
            await repository.UpdateHashes(changed, cancellationToken);
        }
        return available;
    }
}
