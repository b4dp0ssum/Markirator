using Markirator.Core.UseCases.Common;
using Markirator.Core.VectorStore;
using Markirator.Core.VectorStore.Model;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Qdrant.GetQdrantStatus;

/// <summary>
/// Whether local Qdrant is running and installed: file descriptions lose their vector
/// component without it, so show the status before processing starts
/// </summary>
internal class GetQdrantStatus_UseCase(
    IQdrantServer server,
    ILogger<GetQdrantStatus_UseCase> logger)
    : BaseUseCase<EmptyParams, QdrantServerStatus>(logger), IGetQdrantStatus_UseCase
{
    protected override Task<QdrantServerStatus> ExecuteCore(EmptyParams @params, CancellationToken cancellationToken)
    {
        return server.GetStatus(cancellationToken);
    }
}
