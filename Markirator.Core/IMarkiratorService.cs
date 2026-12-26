using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Complex.FilterFilesByTags;
using Markirator.Core.UseCases.Complex.GenerateDescriptionsLlm;
using Markirator.Core.UseCases.Complex.GenerateTagsWD;
using Markirator.Core.UseCases.Complex.GenerateTagsYolo;
using Markirator.Core.UseCases.Complex.ImportToXnView;
using Markirator.Core.UseCases.Complex.ImportFromXnView;
using Markirator.Core.UseCases.Complex.LoadModelWD;
using Markirator.Core.UseCases.Complex.LoadModelYolo;
using Markirator.Core.UseCases.Complex.ReindexPath;
using Markirator.Core.UseCases.Complex.SearchByDescription;
using Markirator.Core.UseCases.Complex.SearchByFace;
using Markirator.Core.UseCases.Directories.GetDirectoriesForGallery;
using Markirator.Core.UseCases.FileAttributes.AddFileAttributes;
using Markirator.Core.UseCases.FileAttributes.CreateOrUpdateFileAttribute;
using Markirator.Core.UseCases.FileAttributes.DeleteFileAttributesByIds;
using Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;
using Markirator.Core.UseCases.FileAttributes.GetFileAttributes;
using Markirator.Core.UseCases.Files.CopyFiles;
using Markirator.Core.UseCases.Files.DeleteFilesByIds;
using Markirator.Core.UseCases.Files.GetFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Files.GetFileInfosForDirectory;
using Markirator.Core.UseCases.Files.GetTaggedFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Galleries.CreateOrUpdateGallery;
using Markirator.Core.UseCases.Galleries.DeleteGallery;
using Markirator.Core.UseCases.Qdrant.ReindexDescriptions;
using Markirator.Core.UseCases.Tools.Targets;
using Markirator.Core.VectorStore.Model;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core;

public interface IMarkiratorService
{
    Task<ImageSet[]> GetSets(UseCases.Sets.GetSets.GetSets_Params request, CancellationToken cancellationToken = default);
    Task<ImageSet> CreateSet(UseCases.Sets.CreateSet.CreateSet_Params request, CancellationToken cancellationToken = default);
    Task<ImageSet> RenameSet(UseCases.Sets.RenameSet.RenameSet_Params request, CancellationToken cancellationToken = default);
    Task<ImageSet> MoveSet(UseCases.Sets.MoveSet.MoveSet_Params request, CancellationToken cancellationToken = default);
    Task DeleteSet(UseCases.Sets.DeleteSet.DeleteSet_Params request, CancellationToken cancellationToken = default);
    Task<ImageSet> DuplicateSet(UseCases.Sets.DuplicateSet.DuplicateSet_Params request, CancellationToken cancellationToken = default);
    Task<FileInfo[]> GetSetFiles(UseCases.Sets.GetSetFiles.GetSetFiles_Params request, CancellationToken cancellationToken = default);
    Task AddFilesToSet(UseCases.Sets.AddFilesToSet.AddFilesToSet_Params request, CancellationToken cancellationToken = default);
    Task RemoveFilesFromSet(UseCases.Sets.RemoveFilesFromSet.RemoveFilesFromSet_Params request, CancellationToken cancellationToken = default);
    Task<UseCases.Complex.GroupImagesPerceptualHash.GroupImagesPerceptualHash_Result> GroupImagesPerceptualHash(
        UseCases.Complex.GroupImagesPerceptualHash.GroupImagesPerceptualHash_Params request, CancellationToken cancellationToken = default);
    Task<UseCases.Complex.GroupImagesClip.GroupImagesClip_Result> GroupImagesClip(
        UseCases.Complex.GroupImagesClip.GroupImagesClip_Params request, CancellationToken cancellationToken = default);
    Task<UseCases.Complex.FindRestoreMatches.RestoreScope[]> GetRestoreScopes(CancellationToken cancellationToken = default);
    Task<UseCases.Complex.FindRestoreMatches.FindRestoreMatches_Result> FindRestoreMatches(
        UseCases.Complex.FindRestoreMatches.FindRestoreMatches_Params request, CancellationToken cancellationToken = default);
    Task<int> RestoreAttributes(UseCases.Complex.RestoreAttributes.RestoreAttributes_Params request, CancellationToken cancellationToken = default);
    Task LoadModelWD(LoadModelWD_Params @params, CancellationToken cancellationToken = default);
    Task<int> CountTargets(Targets @params, CancellationToken cancellationToken = default);
    Task GenerateTagsWD(GenerateTagsWD_Params @params, CancellationToken cancellationToken = default);
    Task LoadModelYolo(LoadModelYolo_Params @params, CancellationToken cancellationToken = default);
    Task GenerateTagsYolo(GenerateTagsYolo_Params @params, CancellationToken cancellationToken = default);
    Task<ImportToXnView_Result> ImportToXnView(ImportToXnView_Params @params, CancellationToken cancellationToken = default);
    Task<ImportFromXnView_Result> ImportFromXnView(ImportFromXnView_Params @params, CancellationToken cancellationToken = default);

    // LLM
    Task<GenerateDescriptionsLlm_Result> GenerateDescriptionsLlm(GenerateDescriptionsLlm_Params @params, CancellationToken cancellationToken = default);
    Task<FileSearchHit[]> SearchByDescription(SearchByDescription_Params @params, CancellationToken cancellationToken = default);
    Task<FileSearchHit[]> SearchByFace(SearchByFace_Params @params, CancellationToken cancellationToken = default);

    // QDRANT

    /// <summary>
    /// Whether Qdrant is listening at the configured address and its executable has been found
    /// </summary>
    Task<QdrantServerStatus> GetQdrantStatus(CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts local Qdrant if it is not already running
    /// </summary>
    Task<QdrantStartResult> StartQdrant(CancellationToken cancellationToken = default);

    /// <summary>
    /// Number of descriptions embedded using an outdated schema that require reindexing
    /// </summary>
    Task<long> CountOutdatedDescriptions(CancellationToken cancellationToken = default);

    /// <summary>
    /// Recalculates outdated description embeddings. Does not call the vision model.
    /// </summary>
    Task<ReindexDescriptionsResult> ReindexDescriptions(
        ReindexDescriptions_Params @params,
        CancellationToken cancellationToken = default);

    // GALLERIES
    Task<Gallery[]> GetAllGalleries(CancellationToken cancellationToken = default);
    Task<Gallery> CreateOrUpdateGallery(CreateOrUpdateGallery_Params @params, CancellationToken cancellationToken = default);
    Task ReindexPath(ReindexPath_Request request, CancellationToken cancellationToken = default);
    Task DeleteGallery(DeleteGallery_CaseRequest @params, CancellationToken cancellationToken = default);

    // DIRECTORIES
    Task<DirectoryInfo[]> GetDirectoriesForGallery(GetDirectoriesForGallery_Params @params, CancellationToken cancellationToken = default);

    // FILES
    Task<CopyFiles_Result> CopyFiles(CopyFiles_Params @params, CancellationToken cancellationToken = default);
    Task<FileInfo[]> GetRootFileInfosForGallery(GetFileInfosForDirectory_Params @params, CancellationToken cancellationToken = default);
    Task DeleteFilesByIds(DeleteFilesByIds_Params @params, CancellationToken cancellationToken = default);
    Task<Dictionary<Guid, int>> GetFileCountsByDirectoryIds(GetFileCountsByDirectoryIds_Params @params, CancellationToken cancellationToken = default);
    Task<Dictionary<Guid, int>> GetTaggedFileCountsByDirectoryIds(GetTaggedFileCountsByDirectoryIds_Params @params, CancellationToken cancellationToken = default);

    /// <summary>
    /// Files containing all specified tags
    /// </summary>
    Task<FileInfo[]> FilterFilesByTags(FilterFilesByTags_Params @params, CancellationToken cancellationToken = default);

    // FILE ATTRIBUTES
    Task<int> AddFileAttributes(AddFileAttributes_Params @params, CancellationToken cancellationToken = default);
    Task DeleteFileAttributesByIds(DeleteFileAttributesByIds_Params @params, CancellationToken cancellationToken = default);
    Task<FileAttribute> CreateOrUpdateFileAttribute(CreateOrUpdateFileAttribute_Params @params, CancellationToken cancellationToken = default);
    Task<FileAttribute[]> GetFileAttributes(GetFileAttributes_Params @params, CancellationToken cancellationToken = default);
    Task<Dictionary<Guid, int>> GetAttributeCountsByFileIds(GetAttributeCountsByFileIds_Params @params, CancellationToken cancellationToken = default);

    /// <summary>
    /// Dictionary of all known tags
    /// </summary>
    Task<string[]> GetAllTags(CancellationToken cancellationToken = default);
}
