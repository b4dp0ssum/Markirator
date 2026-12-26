using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.XnView.DataAccess.Repositories.Interfaces;
using Markirator.Core.XnView.Entities;

namespace Markirator.Core.XnView.DataAccess.Repositories;

internal class XnViewTagsRepository : IXnViewTagsRepository
{
    private readonly XnViewDbConnectionProvider _provider;

    private SQLiteConnection Db => _provider.Connection;

    public XnViewTagsRepository(XnViewDbConnectionProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    public XnViewTag? Find(string label, int parentId)
    {
        return Db.XnViewTags
            .Where(x => x.ParentId == parentId)
            .Where(x => x.Label == label)
            .FirstOrDefault();
    }

    public XnViewTag[] Find(IEnumerable<string> labels, int parentId)
    {
        return Db.XnViewTags
            .Where(x => x.ParentId == parentId)
            .Where(x => labels.Contains(x.Label ?? string.Empty))
            .ToArray();
    }

    public int GetMaxGroupPosition(int parentId)
    {
        int? maxi = Db.XnViewTags
            .Where(x => x.ParentId == parentId)
            .Select(x => (int?)x.TagGroupId)
            .Max();

        return maxi ?? 0;
    }

    public void Create(XnViewTag newTag)
    {
        newTag.Id = Db.InsertWithInt32Identity(newTag);
    }

    public void InsertAll(IEnumerable<XnViewTag> newTags)
    {
        Db.BulkCopy(newTags);
    }
}