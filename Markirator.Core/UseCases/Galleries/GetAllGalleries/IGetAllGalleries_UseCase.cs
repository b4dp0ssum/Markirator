using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.Galleries.GetAllGalleries;

internal interface IGetAllGalleries_UseCase : IUseCase<EmptyParams, Gallery[]>
{
}