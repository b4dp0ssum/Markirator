using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Complex.CountTargets;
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
using Markirator.Core.UseCases.FileAttributes.GetAllTags;
using Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;
using Markirator.Core.UseCases.FileAttributes.GetFileAttributes;
using Markirator.Core.UseCases.Files.CopyFiles;
using Markirator.Core.UseCases.Files.DeleteFilesByIds;
using Markirator.Core.UseCases.Files.GetFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Files.GetFileInfosForDirectory;
using Markirator.Core.UseCases.Files.GetTaggedFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Galleries.CreateOrUpdateGallery;
using Markirator.Core.UseCases.Galleries.DeleteGallery;
using Markirator.Core.UseCases.Galleries.GetAllGalleries;
using Markirator.Core.UseCases.Qdrant.CountOutdatedDescriptions;
using Markirator.Core.UseCases.Qdrant.GetQdrantStatus;
using Markirator.Core.UseCases.Qdrant.ReindexDescriptions;
using Markirator.Core.UseCases.Qdrant.StartQdrant;
using Markirator.Core.UseCases.Tools.Targets;
using Markirator.Core.VectorStore.Model;
using Microsoft.Extensions.DependencyInjection;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core;

internal class MarkiratorService(IServiceProvider serviceProvider) : IMarkiratorService
{
    public Task<ImageSet[]> GetSets(UseCases.Sets.GetSets.GetSets_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Sets.GetSets.IGetSets_UseCase, UseCases.Sets.GetSets.GetSets_Params, ImageSet[]>(request, cancellationToken);

    public Task<ImageSet> CreateSet(UseCases.Sets.CreateSet.CreateSet_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Sets.CreateSet.ICreateSet_UseCase, UseCases.Sets.CreateSet.CreateSet_Params, ImageSet>(request, cancellationToken);

    public Task<ImageSet> RenameSet(UseCases.Sets.RenameSet.RenameSet_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Sets.RenameSet.IRenameSet_UseCase, UseCases.Sets.RenameSet.RenameSet_Params, ImageSet>(request, cancellationToken);

    public Task<ImageSet> MoveSet(UseCases.Sets.MoveSet.MoveSet_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Sets.MoveSet.IMoveSet_UseCase, UseCases.Sets.MoveSet.MoveSet_Params, ImageSet>(request, cancellationToken);

    public Task DeleteSet(UseCases.Sets.DeleteSet.DeleteSet_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Sets.DeleteSet.IDeleteSet_UseCase, UseCases.Sets.DeleteSet.DeleteSet_Params, EmptyResponse>(request, cancellationToken);

    public Task<ImageSet> DuplicateSet(UseCases.Sets.DuplicateSet.DuplicateSet_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Sets.DuplicateSet.IDuplicateSet_UseCase, UseCases.Sets.DuplicateSet.DuplicateSet_Params, ImageSet>(request, cancellationToken);

    public Task<FileInfo[]> GetSetFiles(UseCases.Sets.GetSetFiles.GetSetFiles_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Sets.GetSetFiles.IGetSetFiles_UseCase, UseCases.Sets.GetSetFiles.GetSetFiles_Params, FileInfo[]>(request, cancellationToken);

    public Task AddFilesToSet(UseCases.Sets.AddFilesToSet.AddFilesToSet_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Sets.AddFilesToSet.IAddFilesToSet_UseCase, UseCases.Sets.AddFilesToSet.AddFilesToSet_Params, EmptyResponse>(request, cancellationToken);

    public Task RemoveFilesFromSet(UseCases.Sets.RemoveFilesFromSet.RemoveFilesFromSet_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Sets.RemoveFilesFromSet.IRemoveFilesFromSet_UseCase, UseCases.Sets.RemoveFilesFromSet.RemoveFilesFromSet_Params, EmptyResponse>(request, cancellationToken);
    public Task<UseCases.Complex.GroupImagesPerceptualHash.GroupImagesPerceptualHash_Result> GroupImagesPerceptualHash(
        UseCases.Complex.GroupImagesPerceptualHash.GroupImagesPerceptualHash_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Complex.GroupImagesPerceptualHash.IGroupImagesPerceptualHash_UseCase,
            UseCases.Complex.GroupImagesPerceptualHash.GroupImagesPerceptualHash_Params,
            UseCases.Complex.GroupImagesPerceptualHash.GroupImagesPerceptualHash_Result>(request, cancellationToken);
    public Task<UseCases.Complex.GroupImagesClip.GroupImagesClip_Result> GroupImagesClip(
        UseCases.Complex.GroupImagesClip.GroupImagesClip_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Complex.GroupImagesClip.IGroupImagesClip_UseCase,
            UseCases.Complex.GroupImagesClip.GroupImagesClip_Params,
            UseCases.Complex.GroupImagesClip.GroupImagesClip_Result>(request, cancellationToken);
    public Task<UseCases.Complex.FindRestoreMatches.RestoreScope[]> GetRestoreScopes(CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Complex.GetRestoreScopes.IGetRestoreScopes_UseCase, EmptyParams,
            UseCases.Complex.FindRestoreMatches.RestoreScope[]>(new EmptyParams(), cancellationToken);

    public Task<UseCases.Complex.FindRestoreMatches.FindRestoreMatches_Result> FindRestoreMatches(
        UseCases.Complex.FindRestoreMatches.FindRestoreMatches_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Complex.FindRestoreMatches.IFindRestoreMatches_UseCase,
            UseCases.Complex.FindRestoreMatches.FindRestoreMatches_Params,
            UseCases.Complex.FindRestoreMatches.FindRestoreMatches_Result>(request, cancellationToken);

    public Task<int> RestoreAttributes(UseCases.Complex.RestoreAttributes.RestoreAttributes_Params request, CancellationToken cancellationToken) =>
        ExecuteUseCase<UseCases.Complex.RestoreAttributes.IRestoreAttributes_UseCase,
            UseCases.Complex.RestoreAttributes.RestoreAttributes_Params, int>(request, cancellationToken);
    public Task LoadModelWD(LoadModelWD_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<ILoadModelWD_UseCase, LoadModelWD_Params, EmptyResponse>(
            @params,
            cancellationToken);
    }

    public Task<int> CountTargets(Targets @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<ICountTargets_UseCase, Targets, int>(
            @params,
            cancellationToken);
    }

    public Task ReindexPath(ReindexPath_Request @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IReindexPath_UseCase, ReindexPath_Request, EmptyResponse>(
            @params,
            cancellationToken);
    }

    public Task GenerateTagsWD(GenerateTagsWD_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGenerateTagsWD_UseCase, GenerateTagsWD_Params, EmptyResponse>(
            @params,
            cancellationToken);
    }

    public Task LoadModelYolo(LoadModelYolo_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<ILoadModelYolo_UseCase, LoadModelYolo_Params, EmptyResponse>(
            @params,
            cancellationToken);
    }

    public Task GenerateTagsYolo(GenerateTagsYolo_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGenerateTagsYolo_UseCase, GenerateTagsYolo_Params, EmptyResponse>(
            @params,
            cancellationToken);
    }

    public Task<ImportToXnView_Result> ImportToXnView(ImportToXnView_Params @params, CancellationToken cancellationToken = default)
    {
        return ExecuteUseCase<IImportToXnView_UseCase, ImportToXnView_Params, ImportToXnView_Result>(
            @params,
            cancellationToken);
    }

    public Task<ImportFromXnView_Result> ImportFromXnView(
        ImportFromXnView_Params @params,
        CancellationToken cancellationToken = default)
    {
        return ExecuteUseCase<IImportFromXnView_UseCase, ImportFromXnView_Params, ImportFromXnView_Result>(
            @params,
            cancellationToken);
    }

    // --- LLM ---

    public Task<GenerateDescriptionsLlm_Result> GenerateDescriptionsLlm(GenerateDescriptionsLlm_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGenerateDescriptionsLlm_UseCase, GenerateDescriptionsLlm_Params, GenerateDescriptionsLlm_Result>(
            @params,
            cancellationToken);
    }

    public Task<FileSearchHit[]> SearchByDescription(SearchByDescription_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<ISearchByDescription_UseCase, SearchByDescription_Params, FileSearchHit[]>(
            @params,
            cancellationToken);
    }

    public Task<FileSearchHit[]> SearchByFace(SearchByFace_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<ISearchByFace_UseCase, SearchByFace_Params, FileSearchHit[]>(
            @params,
            cancellationToken);
    }

    // --- ATTRIBUTES ---

    public Task<int> AddFileAttributes(AddFileAttributes_Params @params, CancellationToken cancellationToken) =>
        ExecuteUseCase<IAddFileAttributes_UseCase, AddFileAttributes_Params, int>(@params, cancellationToken);

    public Task<FileAttribute> CreateOrUpdateFileAttribute(CreateOrUpdateFileAttribute_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<ICreateOrUpdateFileAttribute_UseCase, CreateOrUpdateFileAttribute_Params, FileAttribute>(
            @params,
            cancellationToken);
    }

    public Task DeleteFileAttributesByIds(DeleteFileAttributesByIds_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IDeleteFileAttributesByIds_UseCase, DeleteFileAttributesByIds_Params, EmptyResponse>(
            @params,
            cancellationToken);
    }

    public Task<FileAttribute[]> GetFileAttributes(GetFileAttributes_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGetFileAttributes_UseCase, GetFileAttributes_Params, FileAttribute[]>(
            @params,
            cancellationToken);
    }

    public Task<Dictionary<Guid, int>> GetAttributeCountsByFileIds(GetAttributeCountsByFileIds_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGetAttributeCountsByFileIds_UseCase, GetAttributeCountsByFileIds_Params, Dictionary<Guid, int>>(
            @params,
            cancellationToken);
    }

    // --- GALLERIES ---

    public Task<Gallery[]> GetAllGalleries(CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGetAllGalleries_UseCase, EmptyParams, Gallery[]>(
            new EmptyParams(),
            cancellationToken);
    }

    public Task<Gallery> CreateOrUpdateGallery(CreateOrUpdateGallery_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<ICreateOrUpdateGallery_UseCase, CreateOrUpdateGallery_Params, Gallery>(
            @params,
            cancellationToken);
    }

    public Task DeleteGallery(DeleteGallery_CaseRequest @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IDeleteGallery_UseCase, DeleteGallery_CaseRequest, EmptyResponse>(
            @params,
            cancellationToken);
    }

    // --- DIRECTORIES ---

    public Task<DirectoryInfo[]> GetDirectoriesForGallery(GetDirectoriesForGallery_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGetDirectoriesForGallery_UseCase, GetDirectoriesForGallery_Params, DirectoryInfo[]>(
            @params,
            cancellationToken);
    }

    // --- FILES ---

    public Task<CopyFiles_Result> CopyFiles(CopyFiles_Params @params, CancellationToken cancellationToken) =>
        ExecuteUseCase<ICopyFiles_UseCase, CopyFiles_Params, CopyFiles_Result>(@params, cancellationToken);

    public Task<FileInfo[]> GetRootFileInfosForGallery(GetFileInfosForDirectory_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGetFileInfosForDirectory_UseCase, GetFileInfosForDirectory_Params, FileInfo[]>(
            @params,
            cancellationToken);
    }

    public Task DeleteFilesByIds(DeleteFilesByIds_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IDeleteFilesByIds_UseCase, DeleteFilesByIds_Params, EmptyResponse>(
            @params,
            cancellationToken);
    }

    public Task<Dictionary<Guid, int>> GetFileCountsByDirectoryIds(GetFileCountsByDirectoryIds_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGetFileCountsByDirectoryIds_UseCase, GetFileCountsByDirectoryIds_Params, Dictionary<Guid, int>>(
            @params,
            cancellationToken);
    }

    public Task<Dictionary<Guid, int>> GetTaggedFileCountsByDirectoryIds(GetTaggedFileCountsByDirectoryIds_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGetTaggedFileCountsByDirectoryIds_UseCase, GetTaggedFileCountsByDirectoryIds_Params, Dictionary<Guid, int>>(
            @params,
            cancellationToken);
    }

    public Task<FileInfo[]> FilterFilesByTags(FilterFilesByTags_Params @params, CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IFilterFilesByTags_UseCase, FilterFilesByTags_Params, FileInfo[]>(
            @params,
            cancellationToken);
    }

    public Task<string[]> GetAllTags(CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGetAllTags_UseCase, EmptyParams, string[]>(
            new EmptyParams(),
            cancellationToken);
    }

    // --- QDRANT ---

    public Task<QdrantServerStatus> GetQdrantStatus(CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IGetQdrantStatus_UseCase, EmptyParams, QdrantServerStatus>(
            new EmptyParams(),
            cancellationToken);
    }

    public Task<QdrantStartResult> StartQdrant(CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IStartQdrant_UseCase, EmptyParams, QdrantStartResult>(
            new EmptyParams(),
            cancellationToken);
    }

    public Task<long> CountOutdatedDescriptions(CancellationToken cancellationToken)
    {
        return ExecuteUseCase<ICountOutdatedDescriptions_UseCase, EmptyParams, long>(
            new EmptyParams(),
            cancellationToken);
    }

    public Task<ReindexDescriptionsResult> ReindexDescriptions(
        ReindexDescriptions_Params @params,
        CancellationToken cancellationToken)
    {
        return ExecuteUseCase<IReindexDescriptions_UseCase, ReindexDescriptions_Params, ReindexDescriptionsResult>(
            @params,
            cancellationToken);
    }

    private async Task<TResponse> ExecuteUseCase<TUseCase, TRequest, TResponse>(TRequest request, CancellationToken cancellationToken)
        where TUseCase : IUseCase<TRequest, TResponse>
    {
        using var scope = serviceProvider.CreateScope();
        var useCase = scope.ServiceProvider.GetRequiredService<TUseCase>();
        return await useCase.Execute(request, cancellationToken);
    }
}
