using Markirator.Core.Inference.Faces;
using Markirator.Core.Inference.LlmModels;
using Markirator.Core.Llm.Settings;
using Markirator.Core.Media;
using Markirator.Core.VectorStore;
using Microsoft.Extensions.DependencyInjection;

namespace Markirator.Core.Llm;

internal static class DependencyInjectionExtensions
{
    public static IServiceCollection AddLlm(this IServiceCollection services) => services
        // Reads the Llm section from IConfigurationRoot on each access and holds no state,
        // so it can be a singleton, and must be one because the singletons below depend on it
        .AddSingleton<ILlmSettings, LlmSettings>()

        .AddScoped<ILlmDescriber, LlmDescriber>()
        .AddScoped<IEmbeddingGenerator, OpenAiEmbeddingGenerator>()
        .AddScoped<IVideoFrameExtractor, VideoFrameExtractor>()
        .AddScoped<IDescriptionVectorStore, QdrantDescriptionVectorStore>()

        // Create the Qdrant gRPC channel once per application, not per use case call
        .AddSingleton<IQdrantClientProvider, QdrantClientProvider>()

        // Stateless: the server address and path are reread from settings on every call
        .AddSingleton<IQdrantServer, QdrantServer>()

        // FaceONNX models load slowly, so keep them for the application lifetime
        .AddSingleton<IFaceRecognizer, FaceRecognizer>();
}
