using Markirator.Core.DataAccess.Abstractions;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;

namespace Markirator.Core.DataAccess.Directories;

internal interface IDirectoriesRepository
    : IRepository<DirectoryInfo, DirectoriesQueryParams>
{
}