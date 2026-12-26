using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.Tags;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.FileAttributes.GetAllTags;

/// <summary>
/// Dictionary of all known tags, used for search field autocomplete
/// </summary>
internal class GetAllTags_UseCase(
    IFileAttributesRepository repo,
    ILogger<GetAllTags_UseCase> logger)
    : BaseUseCase<EmptyParams, string[]>(logger), IGetAllTags_UseCase
{
    protected override Task<string[]> ExecuteCore(EmptyParams @params, CancellationToken cancellationToken)
    {
        return repo.GetDistinctValues(TagAttributes.NonTagNames);
    }
}
