using Markirator.Core.DataAccess.Abstractions;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.Galleries;

internal interface IGalleriesRepository : IRepository<Gallery, EmptyQueryParams>
{
}