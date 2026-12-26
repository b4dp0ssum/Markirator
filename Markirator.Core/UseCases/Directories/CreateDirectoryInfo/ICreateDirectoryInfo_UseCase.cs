using Markirator.Core.UseCases.Common;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;

namespace Markirator.Core.UseCases.Directories.CreateDirectoryInfo;

// TODO: this use case appears to be unused and could be removed
internal interface ICreateDirectoryInfo_UseCase : IUseCase<CreateDirectoryInfo_Params, DirectoryInfo>
{
}
