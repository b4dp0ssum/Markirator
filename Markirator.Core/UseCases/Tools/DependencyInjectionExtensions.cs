using Markirator.Core.UseCases.Tools.DescriptionCleanup;
using Markirator.Core.UseCases.Tools.MediaDescription;
using Markirator.Core.UseCases.Tools.SearchHits;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.DependencyInjection;

namespace Markirator.Core.UseCases.Tools;

internal static class DependencyInjectionExtensions
{
    public static IServiceCollection AddTools(this IServiceCollection services)
    {
        return services
            .AddSingleton<Media.PerceptualHash.IImagePerceptualHasher, Media.PerceptualHash.DctImagePerceptualHasher>()
            .AddScoped<FileHashing.IFileHashUpdater, FileHashing.FileHashUpdater>()
            .AddSingleton<ITargetsCollector, TargetsCollector>()
            .AddScoped<IMediaDescriptionBuilder, MediaDescriptionBuilder>()
            .AddScoped<ISearchHitsMapper, SearchHitsMapper>()
            .AddScoped<ISearchScopeResolver, SearchScopeResolver>()
            .AddScoped<IDescriptionCleaner, DescriptionCleaner>();
    }
}
