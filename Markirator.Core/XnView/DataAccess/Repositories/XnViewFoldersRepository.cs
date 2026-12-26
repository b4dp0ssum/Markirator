using Markirator.Core.XnView.DataAccess.Repositories.Interfaces;
using Markirator.Core.XnView.Entities;

namespace Markirator.Core.XnView.DataAccess.Repositories;

internal class XnViewFoldersRepository : IXnViewFoldersRepository
{
    private readonly XnViewDbConnectionProvider _provider;

    private SQLiteConnection Db => _provider.Connection;

    // CTOR
    public XnViewFoldersRepository(XnViewDbConnectionProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    public XnViewFolder[] Find(IEnumerable<string> filePathList)
    {
        return Db.XnViewFolders
            .Where(x => filePathList.Contains(x.FolderPath))
            .ToArray();
    }
}
