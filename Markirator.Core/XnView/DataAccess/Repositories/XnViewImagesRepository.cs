using Markirator.Core.XnView.DataAccess.Repositories.Interfaces;
using Markirator.Core.XnView.Entities;

namespace Markirator.Core.XnView.DataAccess.Repositories;

internal class XnViewImagesRepository : IXnViewImagesRepository
{
    private readonly XnViewDbConnectionProvider _provider;

    private SQLiteConnection Db => _provider.Connection;

    // CTOR
    public XnViewImagesRepository(XnViewDbConnectionProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    public XnViewImage[] Find(IEnumerable<int> xnViewFolderIds)
    {
        return Db.XnViewImages
            .Where(x => xnViewFolderIds.Contains(x.FolderId))
            .ToArray();
    }
}