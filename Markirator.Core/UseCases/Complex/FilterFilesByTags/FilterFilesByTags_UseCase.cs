using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.DataAccess.Galleries;
using Markirator.Core.FileSystem;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.Tags;
using Microsoft.Extensions.Logging;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Complex.FilterFilesByTags;

/// <summary>
/// Filters by a logical tag expression within a gallery or folder tree.
/// </summary>
internal class FilterFilesByTags_UseCase(
    IFileAttributesRepository attributesRepo,
    IFilesRepository filesRepo,
    IDirectoriesRepository directoriesRepo,
    IGalleriesRepository galleriesRepo,
    ILogger<FilterFilesByTags_UseCase> logger)
    : BaseUseCase<FilterFilesByTags_Params, FileInfo[]>(logger), IFilterFilesByTags_UseCase
{
    protected override async Task<FileInfo[]> ExecuteCore(FilterFilesByTags_Params request, CancellationToken cancellationToken)
    {
        var expression = request.Expression ?? string.Join(" AND ", NormalizeTags(request.Tags).Select(TagQuerySyntax.QuoteTag));
        var root = TagQuerySyntax.Parse(expression);

        if (root is null)
            return [];

        var cache = new Dictionary<string, Guid[]>(StringComparer.OrdinalIgnoreCase);
        var attributeCache = new Dictionary<TagQuerySyntax.Attribute, Guid[]>();
        var scopeIds = await GetScopeIds();
        Guid[]? allIds = scopeIds?.ToArray();
        var matched = await Evaluate(root);

        if (scopeIds is not null)
            matched.IntersectWith(scopeIds);

        cancellationToken.ThrowIfCancellationRequested();

        if (matched.Count == 0)
            return [];

        var files = await filesRepo.GetAll(matched);
        return [.. files.OrderBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase)];

        async Task<HashSet<Guid>?> GetScopeIds()
        {
            var galleryId = request.GalleryId;
            string? root = null;

            if (request.DirectoryId is { } directoryId)
            {
                var directory = (await directoriesRepo.GetAll([directoryId])).SingleOrDefault();
                if (directory is null)
                    return [];
                if (galleryId is not null && galleryId != directory.GalleryId)
                    return [];
                galleryId = directory.GalleryId;
                root = DirectoryPath.Normalize(directory.Path);
            }

            if (galleryId is null)
                return null;

            if (root is null && !request.IncludeSubdirectories)
            {
                var galleries = await galleriesRepo.GetAll([galleryId.Value]);
                var gallery = galleries.SingleOrDefault();
                if (gallery is null)
                    return [];

                root = DirectoryPath.Normalize(gallery.RootPath);
            }

            var directoryIds = await directoriesRepo.Search(
                new DirectoriesQueryParams([galleryId.Value]),
                cancellationToken);

            if (root is not null)
            {
                var prefix = DirectoryPath.ChildPrefix(root);
                var directories = await directoriesRepo.GetAll(directoryIds);
                directoryIds = directories
                    .Where(d =>
                    {
                        var path = DirectoryPath.Normalize(d.Path);
                        return path.Equals(root, StringComparison.OrdinalIgnoreCase)
                            || (request.IncludeSubdirectories && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                    })
                    .Select(d => d.Id)
                    .ToArray();
            }

            return (await filesRepo.Search(new(directoryIds, null), cancellationToken)).ToHashSet();
        }

        async Task<HashSet<Guid>> Evaluate(TagQuerySyntax.Node node)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (node)
            {
                case TagQuerySyntax.Tag tag:
                    if (!cache.TryGetValue(tag.Value, out var ids))
                    {
                        ids = await attributesRepo.GetFileIdsByValue(tag.Value, TagAttributes.NonTagNames);
                        cache.Add(tag.Value, ids);
                    }
                    return [.. ids];
                case TagQuerySyntax.Attribute attribute:
                    if (!attributeCache.TryGetValue(attribute, out var attributeIds))
                    {
                        attributeIds = await attributesRepo.GetFileIdsByName(attribute.Name, attribute.Value, cancellationToken);
                        attributeCache.Add(attribute, attributeIds);
                    }
                    return [.. attributeIds];
                case TagQuerySyntax.Not not:
                    allIds ??= await filesRepo.Search(new(null, null));
                    var excluded = await Evaluate(not.Operand);
                    var complement = allIds.ToHashSet();
                    complement.ExceptWith(excluded);
                    return complement;
                case TagQuerySyntax.Binary binary:
                    var left = await Evaluate(binary.Left);
                    var right = await Evaluate(binary.Right);
                    if (binary.IsOr)
                        left.UnionWith(right);
                    else
                        left.IntersectWith(right);
                    return left;
                default:
                    throw new InvalidOperationException("Unknown tag expression node.");
            }
        }
    }

    private static string[] NormalizeTags(string[]? tags)
    {
        if (tags is null)
            return [];

        return [.. tags
            .Select(x => x?.Trim() ?? string.Empty)
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }
}
