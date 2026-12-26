namespace Markirator.Core.UseCases.Common;

internal interface IUseCase<TRequest, TResponse>
{
    Task<TResponse> Execute(TRequest request, CancellationToken cancellationToken);
}

internal interface IUseCase<TRequest> : IUseCase<TRequest, EmptyResponse>
{
}

internal interface IUseCase : IUseCase<EmptyParams, EmptyResponse>
{
}