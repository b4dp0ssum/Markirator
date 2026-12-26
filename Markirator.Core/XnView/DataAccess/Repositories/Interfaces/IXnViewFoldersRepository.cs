using Markirator.Core.XnView.Entities;

namespace Markirator.Core.XnView.DataAccess.Repositories.Interfaces;

internal interface IXnViewFoldersRepository
{
    XnViewFolder[] Find(IEnumerable<string> filePathList);
}