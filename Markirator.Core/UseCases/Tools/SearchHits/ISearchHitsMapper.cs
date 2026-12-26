using Markirator.Core.UseCases.Complex.SearchByDescription;
using Markirator.Core.VectorStore.Model;

namespace Markirator.Core.UseCases.Tools.SearchHits;

/// <summary>
/// Maps vector store search results to files in Markirator galleries
/// </summary>
internal interface ISearchHitsMapper
{
    Task<FileSearchHit[]> Map(IReadOnlyList<DescriptionRecord> records);
}
