using Markirator.Core.UseCases.Common;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Sets.GetSetFiles;

internal interface IGetSetFiles_UseCase : IUseCase<GetSetFiles_Params, FileInfo[]>;
