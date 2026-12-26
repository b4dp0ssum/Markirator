using Markirator.Core.Inference.WD14Models;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.LoadModelWD;

internal class LoadModelWD_UseCase(
    IWD14ImageTagger taggerService,
    ILogger<LoadModelWD_UseCase> logger)
    : BaseUseCase<LoadModelWD_Params, EmptyResponse>(logger), ILoadModelWD_UseCase
{
    protected override async Task<EmptyResponse> ExecuteCore(LoadModelWD_Params request, CancellationToken cancellationToken)
    {
        await taggerService.LoadModelAsync(request.ModelPath, request.TagsPath);
        return new EmptyResponse();
    }
}