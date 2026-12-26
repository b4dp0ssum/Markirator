using Markirator.Core.UseCases.Common;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Complex.FilterFilesByTags;

internal interface IFilterFilesByTags_UseCase : IUseCase<FilterFilesByTags_Params, FileInfo[]>
{
}
