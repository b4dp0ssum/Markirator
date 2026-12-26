using Markirator.Core.XnView.DataAccess;
using Markirator.Core.XnView.DataAccess.Repositories;
using Markirator.Core.XnView.DataAccess.Repositories.Interfaces;
using Markirator.Core.XnView.Settings;
using Markirator.Core.XnView.Tools.Backup;
using Markirator.Core.XnView.Tools.RatingsAssigning;
using Markirator.Core.XnView.Tools.TagsActualization;
using Markirator.Core.XnView.Tools.TagsAssigning;
using Microsoft.Extensions.DependencyInjection;

namespace Markirator.Core.XnView;

internal static class DependencyInjectionExtensions
{
    public static IServiceCollection AddXnView(this IServiceCollection services) => services
        .AddScoped<IXnViewSettings, XnViewSettings>()
        .AddScoped<XnViewDbConnectionProvider>()
        .AddScoped<IXnViewTagsRepository, XnViewTagsRepository>()
        .AddScoped<IXnViewFoldersRepository, XnViewFoldersRepository>()
        .AddScoped<IXnViewImagesRepository, XnViewImagesRepository>()
        .AddScoped<IXnViewAttributesReader, XnViewAttributesReader>()
        .AddScoped<IXnViewDbBackuper, XnViewDbBackuper>()
        .AddScoped<IXnViewTagsActualizer, XnViewTagsActualizer>()
        .AddScoped<IXnViewImageRatingsSetter, XnViewImageRatingsSetter>()
        .AddScoped<IXnViewImageTagsSetter, XnViewImageTagsSetter>();
}
