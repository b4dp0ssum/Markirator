using Markirator.Core.DataAccess;
using Markirator.Core.FileSystem;
using Markirator.Core.Inference;
using Markirator.Core.Llm;
using Markirator.Core.UseCases;
using Markirator.Core.XnView;
using Microsoft.Extensions.DependencyInjection;

namespace Markirator.Core;

public static class DependencyInjectionExtensions
{
    public static void AddCore(this IServiceCollection services)
    {
        services.AddSingleton<IFileSystemManager, FileSystemManager>();
        services.AddInference();
        services.AddLlm();
        services.AddDataAccess();
        services.AddUseCases();
        services.AddXnView();
        services.AddSingleton<IMarkiratorService, MarkiratorService>();
    }
}
