using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Markirator.Core.UseCases.Common;

internal abstract class BaseUseCase<TParams, TResponse>(ILogger logger)
    : IUseCase<TParams, TResponse>
{
    protected readonly ILogger Logger = logger;

    public async Task<TResponse> Execute(TParams request, CancellationToken cancellationToken)
    {
        var name = GetType().Name;
        Logger.LogDebug("{UseCase} params: {@Params}", name, request);
        Logger.LogInformation("{UseCase} started", name);
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await ExecuteCore(request, cancellationToken);
            Logger.LogInformation("{UseCase} completed in {ElapsedMs}ms", name, sw.ElapsedMilliseconds);
            return result;
        }
        catch (OperationCanceledException)
        {
            Logger.LogWarning("{UseCase} cancelled after {ElapsedMs}ms", name, sw.ElapsedMilliseconds);
            throw;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "{UseCase} failed after {ElapsedMs}ms", name, sw.ElapsedMilliseconds);
            throw;
        }
    }

    protected abstract Task<TResponse> ExecuteCore(TParams request, CancellationToken cancellationToken);
}
