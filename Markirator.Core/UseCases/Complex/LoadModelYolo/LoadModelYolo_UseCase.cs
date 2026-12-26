using Markirator.Core.Inference.YoloModels;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.LoadModelYolo;

internal class LoadModelYolo_UseCase(
    IYoloImageTagger taggerService,
    ILogger<LoadModelYolo_UseCase> logger)
    : BaseUseCase<LoadModelYolo_Params, EmptyResponse>(logger), ILoadModelYolo_UseCase
{
    protected override async Task<EmptyResponse> ExecuteCore(LoadModelYolo_Params request, CancellationToken cancellationToken)
    {
        await taggerService.LoadModelAsync(request.ModelPath, request.Mode);
        return new EmptyResponse();
    }
}
