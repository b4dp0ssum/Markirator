using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.FileAttributes.AddFileAttributes;

internal class AddFileAttributes_UseCase(
    IFileAttributesRepository repo,
    ILogger<AddFileAttributes_UseCase> logger)
    : BaseUseCase<AddFileAttributes_Params, int>(logger), IAddFileAttributes_UseCase
{
    protected override Task<int> ExecuteCore(AddFileAttributes_Params request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.FileIds.Length == 0 || request.FileIds.Contains(Guid.Empty))
            throw new ArgumentException("Select indexed files.");
        if (request.Attributes.Length == 0 || request.Attributes.Any(x => string.IsNullOrWhiteSpace(x.Name)))
            throw new ArgumentException("Enter at least one attribute. Each attribute must have a name.");

        var attributes = request.Attributes
            .Select(x => new NewFileAttribute(x.Name.Trim(), x.Value))
            .Distinct()
            .Select(x => FileAttribute.Build(null, Guid.Empty, x.Name, x.Value))
            .ToArray();
        return repo.AddMissing(request.FileIds.Distinct().ToArray(), attributes, cancellationToken);
    }
}
