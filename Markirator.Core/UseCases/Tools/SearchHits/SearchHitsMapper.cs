using Markirator.Core.DataAccess.Files;
using Markirator.Core.UseCases.Complex.SearchByDescription;
using Markirator.Core.VectorStore.Model;

namespace Markirator.Core.UseCases.Tools.SearchHits;

internal class SearchHitsMapper(IFilesRepository filesRepository) : ISearchHitsMapper
{
    public async Task<FileSearchHit[]> Map(IReadOnlyList<DescriptionRecord> records)
    {
        if (records.Count == 0)
            return [];

        var paths = records.Select(x => x.FilePath).Distinct().ToArray();
        var fileInfos = await filesRepository.GetAllByFilePaths(paths);

        var byPath = fileInfos
            .GroupBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        return [.. records
            .Select(record => new FileSearchHit(
                record.FilePath,
                record.Description,
                record.Score,
                byPath.GetValueOrDefault(record.FilePath)))
            .OrderByDescending(x => x.Score)];
    }
}
