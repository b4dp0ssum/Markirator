using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.FileHashing;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.RestoreAttributes;

internal class RestoreAttributes_UseCase(
    IFilesRepository files, IFileAttributesRepository attributes, IFileHashUpdater hashes,
    ILogger<RestoreAttributes_UseCase> logger)
    : BaseUseCase<RestoreAttributes_Params, int>(logger), IRestoreAttributes_UseCase
{
    protected override async Task<int> ExecuteCore(RestoreAttributes_Params request, CancellationToken cancellationToken)
    {
        if (request.TargetId == request.SourceId)
            throw new InvalidOperationException("A file cannot restore itself.");
        var pair = await files.GetAll([request.TargetId, request.SourceId]);
        var target = pair.Single(x => x.Id == request.TargetId);
        var source = pair.Single(x => x.Id == request.SourceId);
        var available = await hashes.Update(pair, cancellationToken);
        if (!File.Exists(target.FilePath) || !available.Contains(target.Id))
            throw new IOException($"Cannot read target file: {target.FilePath}");
        if (!available.Contains(source.Id))
            throw new IOException($"No usable hash for source file: {source.FilePath}");
        if (target.ContentHash != source.ContentHash)
            throw new InvalidOperationException("The files no longer have matching hashes. Run Restore again.");
        return await attributes.CopyMissing(source.Id, target.Id, cancellationToken);
    }
}
