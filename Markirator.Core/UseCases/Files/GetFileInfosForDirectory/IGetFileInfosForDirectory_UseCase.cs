using Markirator.Core.UseCases.Common;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Files.GetFileInfosForDirectory;

internal interface IGetFileInfosForDirectory_UseCase : IUseCase<GetFileInfosForDirectory_Params, FileInfo[]>
{
}
