using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;
using Markirator.Core.XnView.Entities;

namespace Markirator.Core.XnView.Tools.TagsActualization;

/// <summary>
/// A tool for creating missing tags and making a complete list of needed tags 
/// (with loading existing tags from the database)
/// </summary>
internal interface IXnViewTagsActualizer
{
    XnViewTagsDictionary UpdateAndLoadTags(IEnumerable<ImageTagsInfo> fileInfoArr);
}