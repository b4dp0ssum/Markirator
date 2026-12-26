using Markirator.Core.UseCases.Common;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;

namespace Markirator.Core.UseCases.Directories.GetDirectoriesForGallery;

internal interface IGetDirectoriesForGallery_UseCase : IUseCase<GetDirectoriesForGallery_Params, DirectoryInfo[]>
{
}
