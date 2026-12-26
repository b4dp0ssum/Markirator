using Markirator.Core.Inference.WD14Models;
using Markirator.Core.Inference.YoloModels;
using Microsoft.Extensions.DependencyInjection;

namespace Markirator.Core.Inference;

internal static class DependencyInjectionExtensions
{
    public static void AddInference(this IServiceCollection services)
    {
        services.AddSingleton<IWD14ImageTagger, WD14ImageTagger>();
        services.AddSingleton<IYoloImageTagger, YoloImageTagger>();
        services.AddScoped<Clip.IClipImageEncoder, Clip.ClipImageEncoder>();
    }
}
