using Markirator.Core.UseCases.Complex.CountTargets;
using Markirator.Core.UseCases.Complex.FilterFilesByTags;
using Markirator.Core.UseCases.Complex.GenerateDescriptionsLlm;
using Markirator.Core.UseCases.Complex.GenerateTagsWD;
using Markirator.Core.UseCases.Complex.GenerateTagsYolo;
using Markirator.Core.UseCases.Complex.ImportToXnView;
using Markirator.Core.UseCases.Complex.ImportFromXnView;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewFolders;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewImages;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;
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
using Markirator.Core.UseCases.Tools;
using Microsoft.Extensions.DependencyInjection;

namespace Markirator.Core.UseCases;

internal static class DependencyInjectionExtensions
{
    public static IServiceCollection AddUseCases(this IServiceCollection services)
    {
        services.AddTools();

        return services
            .AddScoped<Sets.GetSets.IGetSets_UseCase, Sets.GetSets.GetSets_UseCase>()
            .AddScoped<Sets.CreateSet.ICreateSet_UseCase, Sets.CreateSet.CreateSet_UseCase>()
            .AddScoped<Sets.RenameSet.IRenameSet_UseCase, Sets.RenameSet.RenameSet_UseCase>()
            .AddScoped<Sets.MoveSet.IMoveSet_UseCase, Sets.MoveSet.MoveSet_UseCase>()
            .AddScoped<Sets.DeleteSet.IDeleteSet_UseCase, Sets.DeleteSet.DeleteSet_UseCase>()
            .AddScoped<Sets.DuplicateSet.IDuplicateSet_UseCase, Sets.DuplicateSet.DuplicateSet_UseCase>()
            .AddScoped<Sets.GetSetFiles.IGetSetFiles_UseCase, Sets.GetSetFiles.GetSetFiles_UseCase>()
            .AddScoped<Sets.AddFilesToSet.IAddFilesToSet_UseCase, Sets.AddFilesToSet.AddFilesToSet_UseCase>()
            .AddScoped<Sets.RemoveFilesFromSet.IRemoveFilesFromSet_UseCase, Sets.RemoveFilesFromSet.RemoveFilesFromSet_UseCase>()
            .AddScoped<Complex.GroupImagesPerceptualHash.IGroupImagesPerceptualHash_UseCase, Complex.GroupImagesPerceptualHash.GroupImagesPerceptualHash_UseCase>()
            .AddScoped<Complex.GroupImagesClip.IGroupImagesClip_UseCase, Complex.GroupImagesClip.GroupImagesClip_UseCase>()
            .AddScoped<Complex.FindRestoreMatches.IFindRestoreMatches_UseCase, Complex.FindRestoreMatches.FindRestoreMatches_UseCase>()
            .AddScoped<Complex.GetRestoreScopes.IGetRestoreScopes_UseCase, Complex.GetRestoreScopes.GetRestoreScopes_UseCase>()
            .AddScoped<Complex.RestoreAttributes.IRestoreAttributes_UseCase, Complex.RestoreAttributes.RestoreAttributes_UseCase>()
            .AddScoped<ILoadModelWD_UseCase, LoadModelWD_UseCase>()
            .AddScoped<IReindexPath_UseCase, ReindexPath_UseCase>()
            .AddScoped<IGenerateTagsWD_UseCase, GenerateTagsWD_UseCase>()
            .AddScoped<ICountTargets_UseCase, CountTargets_UseCase>()
            .AddScoped<ILoadModelYolo_UseCase, LoadModelYolo_UseCase>()
            .AddScoped<IGenerateTagsYolo_UseCase, GenerateTagsYolo_UseCase>()

            // LLM
            .AddScoped<IGenerateDescriptionsLlm_UseCase, GenerateDescriptionsLlm_UseCase>()
            .AddScoped<ISearchByDescription_UseCase, SearchByDescription_UseCase>()
            .AddScoped<ISearchByFace_UseCase, SearchByFace_UseCase>()

            // QDRANT
            .AddScoped<IGetQdrantStatus_UseCase, GetQdrantStatus_UseCase>()
            .AddScoped<IStartQdrant_UseCase, StartQdrant_UseCase>()
            .AddScoped<ICountOutdatedDescriptions_UseCase, CountOutdatedDescriptions_UseCase>()
            .AddScoped<IReindexDescriptions_UseCase, ReindexDescriptions_UseCase>()

            .AddScoped<IRequiredXnViewTagsFiller, RequiredXnViewTagsFiller>()
            .AddScoped<IXnViewFoldersFiller, XnViewFoldersFiller>()
            .AddScoped<IXnViewImagesFiller, XnViewImagesFiller>()
            .AddScoped<IImportToXnView_UseCase, ImportToXnView_UseCase>()
            .AddScoped<IImportFromXnView_UseCase, ImportFromXnView_UseCase>()

            // GALLERIES
            .AddScoped<ICreateOrUpdateGallery_UseCase, CreateOrUpdateGallery_UseCase>()
            .AddScoped<IGetAllGalleries_UseCase, GetAllGalleries_UseCase>()
            .AddScoped<IDeleteGallery_UseCase, DeleteGallery_UseCase>()

            // DIRECTORIES
            .AddScoped<IGetDirectoriesForGallery_UseCase, GetDirectoriesForGallery_UseCase>()

            // FILES
            .AddScoped<ICopyFiles_UseCase, CopyFiles_UseCase>()
            .AddScoped<IGetFileInfosForDirectory_UseCase, GetFileInfosForDirectory_UseCase>()
            .AddScoped<IFilterFilesByTags_UseCase, FilterFilesByTags_UseCase>()
            .AddScoped<IDeleteFilesByIds_UseCase, DeleteFilesByIds_UseCase>()
            .AddScoped<IGetFileCountsByDirectoryIds_UseCase, GetFileCountsByDirectoryIds_UseCase>()
            .AddScoped<IGetTaggedFileCountsByDirectoryIds_UseCase, GetTaggedFileCountsByDirectoryIds_UseCase>()

            // FILE ATTRIBUTES
            .AddScoped<IAddFileAttributes_UseCase, AddFileAttributes_UseCase>()
            .AddScoped<IGetFileAttributes_UseCase, GetFileAttributes_UseCase>()
            .AddScoped<IGetAllTags_UseCase, GetAllTags_UseCase>()
            .AddScoped<IGetAttributeCountsByFileIds_UseCase, GetAttributeCountsByFileIds_UseCase>()
            .AddScoped<ICreateOrUpdateFileAttribute_UseCase, CreateOrUpdateFileAttribute_UseCase>()
            .AddScoped<IDeleteFileAttributesByIds_UseCase, DeleteFileAttributesByIds_UseCase>();
    }
}
