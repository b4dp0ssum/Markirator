using Markirator.Core.XnView.Entities;

namespace Markirator.Core.XnView.DataAccess.Repositories.Interfaces;

internal interface IXnViewImagesRepository
{
    XnViewImage[] Find(IEnumerable<int> xnViewFolderIds);
}