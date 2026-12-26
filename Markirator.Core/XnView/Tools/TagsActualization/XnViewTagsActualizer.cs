using LinqToDB;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;
using Markirator.Core.XnView.DataAccess.Repositories.Interfaces;
using Markirator.Core.XnView.Entities;

namespace Markirator.Core.XnView.Tools.TagsActualization;

internal class XnViewTagsActualizer : IXnViewTagsActualizer
{
    private readonly IXnViewTagsRepository _tagsRepo;

    // CTOR
    public XnViewTagsActualizer(IXnViewTagsRepository tagsRepo)
    {
        _tagsRepo = tagsRepo ?? throw new ArgumentNullException(nameof(tagsRepo));
    }

    public XnViewTagsDictionary UpdateAndLoadTags(IEnumerable<ImageTagsInfo> fileInfoArr)
    {
        XnViewTagsDictionary? result = Action(fileInfoArr);
        return result!;
    }

    private XnViewTagsDictionary Action(IEnumerable<ImageTagsInfo> fileInfoArr)
    {
        var result = new XnViewTagsDictionary();

        var newTags = fileInfoArr.SelectMany(x => x.Tags).ToHashSet();

        // Find the root tag
        var rootBooruTag = _tagsRepo.Find(TagsConstants.RootTagLabel, TagsConstants.RootTagsParentId);

        // If root tag does not exist in the database, let's create it
        if (rootBooruTag is null)
        {
            rootBooruTag = new XnViewTag()
            {
                Label = TagsConstants.RootTagLabel,
                ParentId = TagsConstants.RootTagsParentId,
                TagGroupId = 0,
            };
            _tagsRepo.Create(rootBooruTag);
        }

        // Load existing tags from the database that overlap with our set of new tags
        var existedTags = _tagsRepo.Find(newTags, rootBooruTag.Id);
        var exitedTagsLabels = existedTags.Select(x => x.Label).ToHashSet();

        int maxi = _tagsRepo.GetMaxGroupPosition(rootBooruTag.Id);

        var tagsToCreate = newTags
            .Except(exitedTagsLabels)
            .Select(x => XnViewTag.GetNewInstance(x!, rootBooruTag.Id, maxi++))
            .ToArray();

        _tagsRepo.InsertAll(tagsToCreate);

        // Reload the database entries so they already have identifiers
        existedTags = _tagsRepo.Find(newTags, rootBooruTag.Id);
        result.TryAddAll(existedTags);

        return result;
    }
}