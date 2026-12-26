using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.FileAttributes.GetFileAttributes;

internal interface IGetFileAttributes_UseCase : IUseCase<GetFileAttributes_Params, FileAttribute[]>
{
}
