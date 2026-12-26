using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.CountTargets;

internal class CountTargets_UseCase(
    ITargetsCollector targetsCollector,
    ILogger<CountTargets_UseCase> logger)
    : BaseUseCase<Targets, int>(logger), ICountTargets_UseCase
{
    protected override async Task<int> ExecuteCore(Targets request, CancellationToken cancellationToken)
    {
        var fileInfoIds = await targetsCollector.CollectFileInfoIds(request);
        return fileInfoIds.Count;
    }
}